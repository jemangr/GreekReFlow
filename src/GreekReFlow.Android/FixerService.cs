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
        private Action<Fix?, bool>? _apply;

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

        private void TextChanged(FieldText text, Action<Fix?, bool> apply)
        {
            CancelPause();
            if (_follower == null) return;
            _apply = apply;
            apply(_follower.Update(text), false);
            if (!Settings.FinishOnPause) return;
            _onPause = Paused;
            _handler.PostDelayed(_onPause, PauseMilliseconds);
        }

        private void Paused()
        {
            _onPause = null;
            try
            {
                if (_follower != null) _apply?.Invoke(_follower.FinishWord(), true);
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
            private string _wanted = "";                               // the same with the fixes: what the follower knows
            private (int Start, string Typed, string Fixed)? _held;    // a fix that waits for the next word to end
            private readonly List<(int Start, int End)> _replacing = []; // selections made for fixes, reported back like any other

            // The last word, when it was fixed as the keyboard still held it: where it is, how it was typed and how it is now.
            private (int Start, string Typed, string Fixed)? _unfinished;

            public Editor(FixerService service) : base(service) => _service = service;

            public Editor(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

            public override void OnStartInput(EditorInfo attribute, bool restarting)
            {
                base.OnStartInput(attribute, restarting);
                Trace($"start {attribute.PackageName} type {(int)attribute.InputType:x} caret {attribute.InitialSelEnd} restarting {restarting}");
                _replacing.Clear();
                _held = null;
                _unfinished = null;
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
                Forget();
            }

            public override void OnUpdateSelection(int oldSelStart, int oldSelEnd, int newSelStart, int newSelEnd, int candidatesStart, int candidatesEnd)
            {
                base.OnUpdateSelection(oldSelStart, oldSelEnd, newSelStart, newSelEnd, candidatesStart, candidatesEnd);
                Trace($"selection {newSelStart}-{newSelEnd} composing {candidatesStart}-{candidatesEnd} active {_active}");
                if (!_active || _replacing.Remove((newSelStart, newSelEnd))) return;
                try
                {
                    if (newSelStart != newSelEnd) Forget(); // text is selected: not plain typing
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
                    Forget();
                    return;
                }
                string before = text[..around.SelectionStart];
                // More was typed since this change: the next one is on its way, and tells where the caret is now.
                // Not every app says where the text it gives starts, but a short one starts at the start.
                int offset = around.Offset >= 0 ? around.Offset : before.Length < FieldText.Window ? 0 : caret - before.Length;
                if (offset + before.Length != caret) return;
                _caret = caret;
                _before = _wanted = before;
                if (_held is var (start, typed, done))
                {
                    int at = start - offset;
                    if (at >= 0 && at + typed.Length <= before.Length && before.AsSpan(at, typed.Length).SequenceEqual(typed))
                        _wanted = before[..at] + done + before[(at + typed.Length)..];
                    else Forget();
                }
                else if (_unfinished is var (from, word, now) && offset <= from && from - offset <= before.Length && !before.AsSpan(from - offset).SequenceEqual(now))
                {
                    // The keyboard wrote its word before it heard of the fix, and so wrote it again: "κάνειςkaneis ".
                    int again = from - offset + now.Length;
                    if (before.AsSpan(from - offset).StartsWith(now + word)) _wanted = before.Remove(again, word.Length);
                    _unfinished = null;
                }
                _service.TextChanged(new FieldText(_wanted, text[around.SelectionStart..], offset), Apply);
            }

            private void Forget()
            {
                _held = null;
                _unfinished = null;
                _wanted = _before;
                _service.Forget();
            }

            /// <summary>
            /// Selects what the fix replaces and types over it. (Not DeleteSurroundingText: that leaves out the word the
            /// keyboard is still composing, which CommitText then keeps.)
            /// </summary>
            private void Apply(Fix? fix, bool paused)
            {
                if (fix is Fix made) _wanted = _wanted[..^made.Erase] + made.Insert;
                else if (_held != null && !paused && EndsInWord(_before)) return;
                _held = null;
                if (_wanted == _before) return;
                AccessibilityInputConnection? box = CurrentInputConnection;
                if (box == null) return;
                int same = _before.AsSpan().CommonPrefixLength(_wanted);
                string typed = _before[same..], done = _wanted[same..];

                // Letters typed since the text was read stay after the fix. Anything else changed: leave it alone.
                SurroundingText? around = box.GetSurroundingText(FieldText.Window, FieldText.Window, 0);
                int caret = around?.SelectionStart ?? -1; // -1 also when the box doesn't say
                string? now = caret >= 0 && caret == around!.SelectionEnd ? around.Text?[..caret] : null;
                string known = _before[^Math.Min(typed.Length + 20, _before.Length)..];
                int at = now?.LastIndexOf(known, StringComparison.Ordinal) ?? -1;
                if (at < 0 || now!.Length - at - known.Length > 20)
                {
                    Forget();
                    return;
                }
                string since = now[(at + known.Length)..];
                if (!paused && EndsInWord(since))
                {
                    // The next word has started, and the keyboard would type its first letters again if they were replaced.
                    Trace($"held [{typed}] [{done}] then [{since}]");
                    _held = (_caret - typed.Length, typed, done);
                    return;
                }
                Trace($"fix [{typed}] [{done}] then [{since}]");
                Replace(box, _caret - typed.Length, _caret + since.Length, done + since, around!.Text![caret..]);
                int word = _before.Length;
                while (word > 0 && char.IsLetterOrDigit(_before[word - 1])) word--;
                _unfinished = since.Length == 0 && same >= word && _before.Length - word > 1
                    ? (_caret - _before.Length + word, _before[word..], _wanted[word..]) : null;
                _caret += done.Length - typed.Length;
                _before = _wanted;
            }

            private static bool EndsInWord(string text) => text.Length > 0 && char.IsLetterOrDigit(text[^1]);

            private void Replace(AccessibilityInputConnection box, int start, int end, string with, string after)
            {
                for (int tries = 0; tries < 3; tries++)
                {
                    if (end > start)
                    {
                        if (_replacing.Count == 4) _replacing.RemoveAt(0); // not every app reports them
                        _replacing.Add((start, end));
                        box.SetSelection(start, end);
                    }
                    box.CommitText(with, 1, null);

                    // The keyboard may have typed something just before that: put it back in its place.
                    SurroundingText? now = box.GetSurroundingText(FieldText.Window, FieldText.Window, 0);
                    int caret = now?.SelectionStart ?? -1;
                    if (caret < 0 || caret != now!.SelectionEnd || now.Text is not string text) return;
                    if (new FieldText(text[..caret], text[caret..]).PassedByFix(with, after) is not var (since, passed, typed)) return;
                    Trace($"typed during the fix [{typed}]");
                    start += with.Length;
                    end = start + since + passed;
                    with = typed;
                }
            }

            /// <summary>For tools/android/e2e.py only: the app people get never logs what is typed.</summary>
            [System.Diagnostics.Conditional("E2E")]
            private static void Trace(string what) => Log.Info("GreekReFlowTrace", what);
        }
    }
}
