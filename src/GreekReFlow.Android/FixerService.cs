using Android.AccessibilityServices;
using Android.Content;
using Android.OS;
using Android.Runtime;
using Android.Text;
using Android.Util;
using Android.Views.Accessibility;
using Android.Views.InputMethods;
using GreekFlow.Core.SoftKeyboard;
using InputMethod = Android.AccessibilityServices.InputMethod;
using Action = System.Action;
using NodeAction = Android.Views.Accessibility.Action;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>
    /// The Android counterpart of the Windows Program.cs. The phone's own keyboard does the typing; this service hears
    /// of each change of the text, asks the engine (GreekFlow.Core) and carries out the fix. On Android 13 and later it
    /// edits the box as a keyboard does (<see cref="Editor"/>); before that, through the screen's content.
    /// Everything runs on the main thread, except loading the dictionaries.
    /// </summary>
    [Service(Name = "io.github.jemangr.greekreflow.FixerService", Label = "GreekReFlow", Exported = true,
        Permission = "android.permission.BIND_ACCESSIBILITY_SERVICE")]
    [IntentFilter(new[] { "android.accessibilityservice.AccessibilityService" })]
    [MetaData("android.accessibilityservice", Resource = "@xml/accessibility_service")]
    public sealed class FixerService : AccessibilityService
    {
        internal const string Tag = "GreekReFlow";
        private const int PauseMilliseconds = 900;

        /// <summary>The service is on (or not): the app's window shows it.</summary>
        internal static event Action? RunningChanged;
        internal static bool IsRunning { get; private set; }

        private readonly Handler _handler = new Handler(Looper.MainLooper!);
        private Action? _onPause;
        private TextFollower? _follower;
        private int _loadNumber;

        /// <summary>Carries out a fix in the box being typed in.</summary>
        private Action<Fix>? _apply;

        protected override void OnServiceConnected()
        {
            base.OnServiceConnected();
            Settings.Changed += Reload;
            IsRunning = true;
            RunningChanged?.Invoke();
            Reload();
        }

        public override bool OnUnbind(Intent? intent)
        {
            Settings.Changed -= Reload;
            _handler.RemoveCallbacksAndMessages(null);
            _follower = null;
            IsRunning = false;
            RunningChanged?.Invoke();
            return base.OnUnbind(intent);
        }

        public override void OnInterrupt() { }

        private async void Reload()
        {
            int number = ++_loadNumber;
            _follower = null;
            if (!Settings.Enabled) return;
            try
            {
                ITypingEngine engine = await Engines.CreateAsync();
                if (number != _loadNumber || !IsRunning) return; // changed again meanwhile
                _follower = new TextFollower(engine);
                Log.Info(Tag, "Ready");
            }
            catch (Exception ex) { Log.Error(Tag, ex.ToString()); }
        }

        /// <summary>Whether words in this box are fixed: text, not passwords, addresses or numbers, and not in an app the user left out.</summary>
        private static bool IsForText(InputTypes type, string? package)
        {
            if ((type & InputTypes.MaskClass) != InputTypes.ClassText) return false;
            InputTypes variation = type & InputTypes.MaskVariation;
            return variation != (InputTypes.TextVariationPassword & InputTypes.MaskVariation)
                && variation != (InputTypes.TextVariationVisiblePassword & InputTypes.MaskVariation)
                && variation != (InputTypes.TextVariationWebPassword & InputTypes.MaskVariation)
                && variation != (InputTypes.TextVariationEmailAddress & InputTypes.MaskVariation)
                && variation != (InputTypes.TextVariationWebEmailAddress & InputTypes.MaskVariation)
                && variation != (InputTypes.TextVariationUri & InputTypes.MaskVariation)
                && (package == null || !Settings.ExcludedApps.Contains(package));
        }

        /// <summary>Another box, or the caret can't be followed.</summary>
        private void Forget()
        {
            CancelPause();
            _follower?.Reset();
        }

        private void TextChanged(FieldText text, Action<Fix> apply)
        {
            CancelPause();
            if (_follower == null) return;
            _apply = apply;
            if (_follower.Update(text) is Fix fix) apply(fix);
            if (!Settings.FinishOnPause) return;
            _onPause = Paused;
            _handler.PostDelayed(_onPause, PauseMilliseconds);
        }

        private void Paused()
        {
            _onPause = null;
            try
            {
                if (_follower?.FinishWord() is Fix fix) _apply?.Invoke(fix);
            }
            catch (Exception ex) { Failed(ex); }
        }

        private void CancelPause()
        {
            if (_onPause == null) return;
            _handler.RemoveCallbacks(_onPause);
            _onPause = null;
        }

        private void Failed(Exception ex)
        {
            Log.Error(Tag, ex.ToString());
            Forget();
        }

        // ---- Android 13 and later: the box as a keyboard sees it ----

        [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
        public override InputMethod OnCreateInputMethod() => new Editor(this);

        [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
        private sealed class Editor : InputMethod
        {
            private readonly FixerService _service = null!;
            private bool _active;
            private int _composing; // how much of the text before the caret the keyboard is still composing
            private string _before = "";

            public Editor(FixerService service) : base(service) => _service = service;

            public Editor(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

            public override void OnStartInput(EditorInfo attribute, bool restarting)
            {
                base.OnStartInput(attribute, restarting);
                _composing = 0;
                try
                {
                    _service.Forget();
                    _active = IsForText(attribute.InputType, attribute.PackageName);
                    if (_active) Look(null);
                }
                catch (Exception ex) { _service.Failed(ex); }
            }

            public override void OnFinishInput()
            {
                base.OnFinishInput();
                _active = false;
                _service.Forget();
            }

            public override void OnUpdateSelection(int oldSelStart, int oldSelEnd, int newSelStart, int newSelEnd, int candidatesStart, int candidatesEnd)
            {
                base.OnUpdateSelection(oldSelStart, oldSelEnd, newSelStart, newSelEnd, candidatesStart, candidatesEnd);
                if (!_active) return;
                try
                {
                    // Text is selected, or the keyboard is composing somewhere else: not plain typing.
                    if (newSelStart != newSelEnd || (candidatesStart >= 0 && candidatesEnd != newSelEnd))
                    {
                        _service.Forget();
                        return;
                    }
                    _composing = candidatesStart >= 0 ? newSelEnd - candidatesStart : 0;
                    Look(newSelEnd);
                }
                catch (Exception ex) { _service.Failed(ex); }
            }

            private void Look(int? caret)
            {
                if (_service._follower == null) return;
                SurroundingText? around = CurrentInputConnection?.GetSurroundingText(FieldText.Window, FieldText.Window, 0);
                if (around?.Text is not string text || around.SelectionStart != around.SelectionEnd || around.SelectionStart < 0)
                {
                    _service.Forget();
                    return;
                }
                FieldText now = new FieldText(text[..around.SelectionStart], text[around.SelectionStart..], Math.Max(around.Offset, 0));
                // More was typed since: that change is reported next, and what is being composed then is known.
                if (caret != null && around.Offset >= 0 && now.Caret != caret) return;
                _before = now.Before;
                _service.TextChanged(now, Apply);
            }

            private void Apply(Fix fix)
            {
                AccessibilityInputConnection? box = CurrentInputConnection;
                if (box == null) return;
                // Text still being composed is replaced as a whole by what is committed; deleting counts from before it.
                string insert = fix.Insert;
                int delete = fix.Erase - _composing;
                if (delete < 0)
                {
                    insert = _before[^_composing..^fix.Erase] + insert;
                    delete = 0;
                }
                if (delete > 0) box.DeleteSurroundingText(delete, 0);
                box.CommitText(insert, 1, null);
                _composing = 0;
                _before = _before[..^fix.Erase] + fix.Insert;
            }
        }

        // ---- Android 12 and earlier: the box as part of the screen ----

        private AccessibilityNodeInfo? _box;

        public override void OnAccessibilityEvent(AccessibilityEvent? e)
        {
            if (e == null || OperatingSystem.IsAndroidVersionAtLeast(33)) return;
            try
            {
                AccessibilityNodeInfo? box = e.Source;
                if (box == null || !box.Refresh() || !box.Editable || box.Password || !box.Focused || !IsForText(box.InputType, box.PackageName))
                {
                    if (e.EventType == EventTypes.ViewFocused) Forget();
                    return;
                }
                if (_box == null || !_box.Equals(box)) Forget();
                _box = box;
                string text = box.ShowingHintText ? "" : box.Text ?? "";
                int caret = box.TextSelectionStart;
                if (caret < 0 && text.Length == 0) caret = 0;
                if (caret < 0 || caret > text.Length || caret != Math.Max(box.TextSelectionEnd, 0)) { Forget(); return; }

                int start = Math.Max(0, caret - FieldText.Window), end = Math.Min(text.Length, caret + FieldText.Window);
                TextChanged(new FieldText(text[start..caret], text[caret..end], start), fix =>
                {
                    int from = caret - fix.Erase;
                    Bundle change = new Bundle();
                    change.PutCharSequence(AccessibilityNodeInfo.ActionArgumentSetTextCharsequence, new Java.Lang.String(text[..from] + fix.Insert + text[caret..]));
                    if (!box.PerformAction(NodeAction.SetText, change)) { Forget(); return; }
                    Bundle selection = new Bundle();
                    selection.PutInt(AccessibilityNodeInfo.ActionArgumentSelectionStartInt, from + fix.Insert.Length);
                    selection.PutInt(AccessibilityNodeInfo.ActionArgumentSelectionEndInt, from + fix.Insert.Length);
                    box.PerformAction(NodeAction.SetSelection, selection);
                });
            }
            catch (Exception ex) { Failed(ex); }
        }
    }
}
