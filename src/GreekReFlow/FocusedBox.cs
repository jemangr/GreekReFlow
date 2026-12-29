using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>What is known about the box being typed in.</summary>
    internal enum BoxKind
    {
        /// <summary>Not asked yet, no answer yet, or the program doesn't say: it may be for a password.</summary>
        Unknown,
        Text,
        Password,
    }

    /// <summary>
    /// Asks Windows whether the box being typed in is for a password, so GreekFlow leaves it alone. Only that is asked:
    /// never what the box holds.
    /// </summary>
    /// <remarks>
    /// An old-style box says so in its window style. Browsers and newer apps say so through UI Automation, which can take
    /// long to answer, so it is asked on a thread of its own and the keyboard hook never waits: it asks at the first key in
    /// a box, and the answer is usually there well before the word ends. Everything else runs on the hook's thread.
    /// </remarks>
    internal static class FocusedBox
    {
        private const int AskAgainMs = 300;       // no answer: a browser gives one only some time after it is first asked
        private const int MaxAsksWithoutAnswer = 6;
        private const int AnswerGoodForMs = 3000; // a page may move to its next box by itself

        private static readonly AutoResetEvent _ask = new AutoResetEvent(false);
        private static Thread? _thread;
        // The box in question (counts up at every click, Tab, window change…), and the last answer with the box it is for.
        private static volatile int _box;
        private static volatile Answer _answer = new Answer(0, BoxKind.Unknown);
        private static int _asks;
        private static long _askedAt;

        private sealed record Answer(int Box, BoxKind Kind);

        /// <summary>The next key may go to another box.</summary>
        public static void Changed()
        {
            _box++;
            _asks = 0;
        }

        /// <summary>What is known now about the box, asking in the background if needed. Never waits.</summary>
        public static BoxKind Kind()
        {
            Answer answer = _answer;
            BoxKind kind = answer.Box == _box ? answer.Kind : BoxKind.Unknown;
            long since = Environment.TickCount64 - _askedAt;
            // The first answer may still be about the box before (the focus moves a moment after Tab), so it is asked twice.
            int soon = kind == BoxKind.Unknown ? MaxAsksWithoutAnswer : 2;
            if (_asks == 0 || since >= (_asks < soon ? AskAgainMs : AnswerGoodForMs))
            {
                _asks++;
                _askedAt = Environment.TickCount64;
                if (_thread == null)
                {
                    _thread = new Thread(AnswerQuestions) { IsBackground = true, Name = "Focused box" };
                    _thread.SetApartmentState(ApartmentState.MTA);
                    _thread.Start();
                }
                _ask.Set();
            }
            return kind;
        }

        private static void AnswerQuestions()
        {
            IUIAutomation? automation = null;
            while (true)
            {
                _ask.WaitOne();
                int box = _box;
                BoxKind kind = BoxKind.Unknown;
                try
                {
                    kind = FromWindowStyle();
                    if (kind == BoxKind.Unknown)
                    {
                        automation ??= (IUIAutomation)new CUIAutomation();
                        kind = FromAutomation(automation);
                    }
                }
                catch { /* the box is gone, or its program doesn't answer: not known */ }
                _answer = new Answer(box, kind);
            }
        }

        /// <summary>The classic text box ("Edit") and those built on it, as in Windows' own dialogs.</summary>
        private static BoxKind FromWindowStyle()
        {
            GUITHREADINFO info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            uint thread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
            if (thread == 0 || !GetGUIThreadInfo(thread, ref info) || info.hwndFocus == IntPtr.Zero) return BoxKind.Unknown;
            StringBuilder name = new StringBuilder(128);
            if (GetClassName(info.hwndFocus, name, name.Capacity) == 0) return BoxKind.Unknown;
            string className = name.ToString();
            if (!className.Equals("Edit", StringComparison.OrdinalIgnoreCase) && !className.Contains(".EDIT.", StringComparison.OrdinalIgnoreCase)
                && !className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase)) return BoxKind.Unknown;
            const int GWL_STYLE = -16, ES_PASSWORD = 0x20;
            return (GetWindowLong(info.hwndFocus, GWL_STYLE) & ES_PASSWORD) != 0 ? BoxKind.Password : BoxKind.Text;
        }

        private static BoxKind FromAutomation(IUIAutomation automation)
        {
            const int ControlTypeProperty = 30003, IsPasswordProperty = 30019, EditControl = 50004, DocumentControl = 50030;
            if (automation.GetFocusedElement(out IUIAutomationElement? element) < 0 || element == null) return BoxKind.Unknown;
            try
            {
                if (element.GetCurrentPropertyValue(IsPasswordProperty, out object? password) >= 0 && password is true) return BoxKind.Password;
                if (element.GetCurrentPropertyValue(ControlTypeProperty, out object? type) < 0) return BoxKind.Unknown;
                // Word's page is a "document" too; but a browser's may be hiding the box that really has the focus.
                return type is EditControl || (type is DocumentControl && !InBrowser()) ? BoxKind.Text : BoxKind.Unknown;
            }
            finally
            {
                Marshal.ReleaseComObject(element);
            }
        }

        private static bool InBrowser()
        {
            StringBuilder name = new StringBuilder(64);
            return GetClassName(GetForegroundWindow(), name, name.Capacity) == 0 || name.ToString() is "Chrome_WidgetWin_1" or "MozillaWindowClass";
        }

        [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
        private class CUIAutomation { }

        // Only the methods used have their real parameters; the ones before them keep the order of the interface.
        [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUIAutomation
        {
            void CompareElements();
            void CompareRuntimeIds();
            void GetRootElement();
            void ElementFromHandle();
            void ElementFromPoint();
            [PreserveSig] int GetFocusedElement(out IUIAutomationElement? element);
        }

        [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUIAutomationElement
        {
            void SetFocus();
            void GetRuntimeId();
            void FindFirst();
            void FindAll();
            void FindFirstBuildCache();
            void FindAllBuildCache();
            void BuildUpdatedCache();
            [PreserveSig] int GetCurrentPropertyValue(int property, [MarshalAs(UnmanagedType.Struct)] out object? value);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public int left, top, right, bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder className, int maxCount);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);
    }
}
