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

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>
    /// The Android counterpart of the Windows Program.cs. The phone's own keyboard does the typing; this service hears
    /// of each change of the text, asks the engine (GreekFlow.Core) and carries out the fix, editing the box as a keyboard
    /// does (<see cref="Editor"/>). That needs Android 13. Before it, a service can only replace the whole text of a box
    /// through the screen's content, which loses letters while someone types and does nothing on web pages.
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
            Log.Info(Tag, "On");
            Settings.Changed += Reload;
            IsRunning = true;
            RunningChanged?.Invoke();
            Reload();
        }

        public override bool OnUnbind(Intent? intent)
        {
            Log.Info(Tag, "Off");
            Settings.Changed -= Reload;
            _handler.RemoveCallbacksAndMessages(null);
            _follower = null;
            IsRunning = false;
            RunningChanged?.Invoke();
            return base.OnUnbind(intent);
        }

        public override void OnInterrupt() { }

        /// <summary>None are asked for: the service sees nothing of the screen.</summary>
        public override void OnAccessibilityEvent(AccessibilityEvent? e) { }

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
        public override InputMethod OnCreateInputMethod() => new Editor(this);
        private sealed class Editor : InputMethod
        {
            private readonly FixerService _service = null!;
            private bool _active;
            private int _caret;
            private string _before = "";
            private (int Start, int End)? _replacing; // the selection made for a fix, reported back like any other

            public Editor(FixerService service) : base(service) => _service = service;

            public Editor(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

            public override void OnStartInput(EditorInfo attribute, bool restarting)
            {
                base.OnStartInput(attribute, restarting);
                Trace($"start {attribute.PackageName} type {(int)attribute.InputType:x} caret {attribute.InitialSelEnd} restarting {restarting}");
                _replacing = null;
                try
                {
                    _service.Forget();
                    _active = IsForText(attribute.InputType, attribute.PackageName);
                    if (_active && attribute.InitialSelEnd >= 0) Look(attribute.InitialSelEnd);
                }
                catch (Exception ex) { _service.Failed(ex); }
            }

            public override void OnFinishInput()
            {
                base.OnFinishInput();
                Trace("finish");
                _active = false;
                _service.Forget();
            }

            public override void OnUpdateSelection(int oldSelStart, int oldSelEnd, int newSelStart, int newSelEnd, int candidatesStart, int candidatesEnd)
            {
                base.OnUpdateSelection(oldSelStart, oldSelEnd, newSelStart, newSelEnd, candidatesStart, candidatesEnd);
                Trace($"selection {newSelStart}-{newSelEnd} composing {candidatesStart}-{candidatesEnd} active {_active}");
                if (!_active || _replacing == (newSelStart, newSelEnd)) return;
                _replacing = null;
                try
                {
                    if (newSelStart != newSelEnd) _service.Forget(); // text is selected: not plain typing
                    else Look(newSelEnd);
                }
                catch (Exception ex) { _service.Failed(ex); }
            }

            private void Look(int caret)
            {
                if (_service._follower == null) return;
                SurroundingText? around = CurrentInputConnection?.GetSurroundingText(FieldText.Window, FieldText.Window, 0);
                Trace($"text [{around?.Text}] {around?.SelectionStart}-{around?.SelectionEnd} from {around?.Offset}");
                if (around?.Text is not string text || around.SelectionStart != around.SelectionEnd || around.SelectionStart < 0)
                {
                    _service.Forget();
                    return;
                }
                string before = text[..around.SelectionStart];
                // More was typed since this change: the next one is on its way, and tells where the caret is now.
                // Not every app says where the text it gives starts, but a short one starts at the start.
                int offset = around.Offset >= 0 ? around.Offset : before.Length < FieldText.Window ? 0 : caret - before.Length;
                if (offset + before.Length != caret) return;
                _caret = caret;
                _before = before;
                _service.TextChanged(new FieldText(before, text[around.SelectionStart..], offset), Apply);
            }

            /// <summary>
            /// Selects what the fix replaces and types over it. (Not DeleteSurroundingText: that leaves out the word the
            /// keyboard is still composing, which CommitText then keeps.)
            /// </summary>
            private void Apply(Fix fix)
            {
                AccessibilityInputConnection? box = CurrentInputConnection;
                if (box == null) return;
                // Letters typed since the text was read stay after the fix. Anything else changed: leave it alone.
                SurroundingText? around = box.GetSurroundingText(FieldText.Window, 0, 0);
                int caret = around?.SelectionStart ?? -1; // -1 also when the box doesn't say
                string? now = caret >= 0 && caret == around!.SelectionEnd ? around.Text?[..caret] : null;
                string replaced = _before[^Math.Min(fix.Erase + 20, _before.Length)..];
                int at = now?.LastIndexOf(replaced, StringComparison.Ordinal) ?? -1;
                if (at < 0 || now!.Length - at - replaced.Length > 20)
                {
                    _service.Forget();
                    return;
                }
                string typedSince = now[(at + replaced.Length)..];
                Trace($"fix -{fix.Erase} [{fix.Insert}] then [{typedSince}]");
                int start = _caret - fix.Erase, end = _caret + typedSince.Length;
                if (end > start)
                {
                    _replacing = (start, end);
                    box.SetSelection(start, end);
                }
                box.CommitText(fix.Insert + typedSince, 1, null);
                _caret += fix.Insert.Length - fix.Erase;
                _before = _before[..^fix.Erase] + fix.Insert;
            }

            /// <summary>For tools/android/e2e.py only: the app people get never logs what is typed.</summary>
            [System.Diagnostics.Conditional("E2E")]
            private static void Trace(string what) => Log.Info("GreekReFlowTrace", what);
        }
    }
}
