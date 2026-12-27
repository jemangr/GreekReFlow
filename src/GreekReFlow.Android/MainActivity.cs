using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Text;
using Android.Util;
using Android.Views;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>The app's one window: turning it on, a box to try it in, and the settings. Colors as in the Windows version.</summary>
    [Activity(Name = "io.github.jemangr.greekreflow.MainActivity", Label = "GreekReFlow", MainLauncher = true, Exported = true,
        LaunchMode = LaunchMode.SingleTask, WindowSoftInputMode = SoftInput.AdjustResize)]
    public sealed class MainActivity : Activity
    {
        private static readonly Color Accent = Color.Rgb(0, 152, 230);
        private bool Dark => (Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
        private Color Ink => Dark ? Color.Rgb(242, 242, 242) : Color.Rgb(26, 26, 26);
        private Color Muted => Dark ? Color.Rgb(160, 160, 160) : Color.Rgb(96, 96, 96);
        private Color Surface => Dark ? Color.Rgb(44, 44, 44) : Color.White;
        private Color Edge => Dark ? Color.Rgb(70, 70, 70) : Color.Rgb(222, 222, 222);

        private LinearLayout _status = null!;
        private EditText _try = null!;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Build();
        }

        protected override void OnResume()
        {
            base.OnResume();
            FixerService.RunningChanged += ShowStatus;
            Settings.Changed += ShowStatus; // paused from the tile
            ShowStatus();
        }

        protected override void OnPause()
        {
            FixerService.RunningChanged -= ShowStatus;
            Settings.Changed -= ShowStatus;
            base.OnPause();
        }

        private void Build()
        {
            LinearLayout page = Column();
            page.SetPadding(Dp(16), Dp(12), Dp(16), Dp(24));

            LinearLayout header = new LinearLayout(this);
            header.SetGravity(GravityFlags.CenterVertical);
            ImageView logo = new ImageView(this);
            logo.SetImageResource(Resource.Mipmap.ic_launcher);
            header.AddView(logo, new LinearLayout.LayoutParams(Dp(44), Dp(44)));
            TextView name = Label("GreekReFlow", 22, Ink, bold: true);
            name.SetPadding(Dp(12), 0, 0, 0);
            header.AddView(name, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
            header.AddView(Button(Settings.English ? "ΕΛ" : "EN", () => { Settings.English = !Settings.English; Build(); ShowStatus(); }, filled: false));
            page.AddView(header);

            _status = Card(page);

            Heading(page, L.TryHeading);
            LinearLayout tryCard = Card(page);
            _try = new EditText(this) { TextSize = 17, Background = null, ContentDescription = L.TryHeading };
            _try.SetTextColor(Ink);
            _try.SetHintTextColor(Muted);
            _try.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences;
            _try.SetMinLines(2);
            _try.Gravity = GravityFlags.Top;
            tryCard.AddView(_try);
#if E2E
            EditText box = _try;
            void Tell()
            {
                int[] at = new int[2];
                box.GetLocationOnScreen(at);
                Log.Info("GreekReFlowE2E", $"BOX {at[0] + box.Width / 2} {at[1] + box.Height / 2} [{box.Text!.Replace("\n", "\\n")}]");
            }
            box.AfterTextChanged += (_, _) => Tell();
            box.ViewTreeObserver!.GlobalLayout += (_, _) => Tell();
#endif

            Heading(page, L.ModeHeading);
            LinearLayout modes = Card(page);
#if E2E
            if (Intent?.GetStringExtra("mode") is string wanted)
            {
                Settings.Greeklish = wanted.Contains("Greeklish");
                Settings.KeyboardFix = wanted.Contains("KeyboardFix");
            }
#endif
            void ShowHint() => _try.Hint = !Settings.KeyboardFix ? L.TryHintGreeklish : !Settings.Greeklish ? L.TryHintKeyboard : L.TryHintBoth;
            Option(modes, L.ModeGreeklish, L.ModeGreeklishDetail, Settings.Greeklish, on => { Settings.Greeklish = on; ShowHint(); });
            Option(modes, L.ModeKeyboardFix, L.ModeKeyboardFixDetail, Settings.KeyboardFix, on => { Settings.KeyboardFix = on; ShowHint(); });
            ShowHint();

            Heading(page, L.OptionsHeading);
            LinearLayout options = Card(page);
            Option(options, L.FinishOnPause, L.FinishOnPauseDetail, Settings.FinishOnPause, on => Settings.FinishOnPause = on);
            Option(options, L.Undo, L.UndoDetail, Settings.Undo, on => Settings.Undo = on);
            Option(options, L.QuestionMark, L.QuestionMarkDetail, Settings.GreekQuestionMark, on => Settings.GreekQuestionMark = on);

            Heading(page, L.ListsHeading);
            LinearLayout lists = Card(page);
            Row(lists, L.KeptWords, null, null, EditKeptWords);
            Row(lists, L.ExcludedApps, null, null, PickExcludedApps);

            string version = PackageManager!.GetPackageInfo(PackageName!, PackageManager.PackageInfoFlags.Of(0L))!.VersionName!;
            Heading(page, L.UpdateHeading);
            Row(Card(page), L.Update, L.UpdateDetail(version), null, DownloadUpdate);

            Heading(page, L.TipsHeading);
            Card(page).AddView(Label(L.Tips, 14, Ink));

            TextView about = Label(L.About(version), 12, Muted);
            about.SetPadding(Dp(4), Dp(20), Dp(4), 0);
            page.AddView(about);

            ScrollView scroll = new ScrollView(this) { FillViewport = true };
            scroll.AddView(page);
            FrameLayout window = new FrameLayout(this);
            window.SetFitsSystemWindows(true); // clear of the status bar, the navigation bar and the keyboard
            window.AddView(scroll);
            SetContentView(window);
            // The box takes the focus only when tapped: the keyboard shouldn't cover the page at start.
            page.Focusable = page.FocusableInTouchMode = true;
            page.RequestFocus();
        }

        // ---- On, paused, or not allowed yet ----

        private void ShowStatus()
        {
            _status.RemoveAllViews();
            bool running = FixerService.IsRunning;
            if (running)
            {
                bool on = Settings.Enabled;
                Switch toggle = new Switch(this) { Checked = on };
                Row(_status, on ? L.StatusOn : L.StatusPaused, on ? L.StatusOnDetail : L.StatusPausedDetail, toggle, () => Settings.Enabled = !on, strong: true);
                return;
            }

            _status.AddView(Label(L.StatusNeedsPermission, 18, Ink, bold: true));
            _status.AddView(Spaced(Label(L.SetupWhy, 14, Ink), 8));
            _status.AddView(Spaced(Label(L.SetupStep, 14, Ink), 12));
            _status.AddView(Spaced(Button(L.SetupOpen, () => StartActivity(new Intent(Android.Provider.Settings.ActionAccessibilitySettings)), filled: true), 12));
            _status.AddView(Spaced(Label(L.SetupRestricted, 13, Muted), 16));
            _status.AddView(Spaced(Button(L.SetupAppInfo, () => StartActivity(new Intent(Android.Provider.Settings.ActionApplicationDetailsSettings,
                Android.Net.Uri.Parse("package:" + PackageName))), filled: false), 8));
        }

        // ---- Updates ----

        /// <summary>Always the latest version: the file on the "downloads" branch is replaced by each new one.</summary>
        private const string LatestApk = "https://github.com/jemangr/GreekReFlow/raw/downloads/GreekReFlow.apk";

        /// <summary>The browser downloads it: this app has no internet permission, so it can't look for a new version itself.</summary>
        private void DownloadUpdate()
        {
            try { StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(LatestApk))); }
            catch (ActivityNotFoundException) { Toast.MakeText(this, L.NoBrowser + LatestApk, ToastLength.Long)!.Show(); }
        }

        // ---- The lists ----

        private void EditKeptWords()
        {
            EditText words = new EditText(this) { Text = string.Join("\n", Settings.KeptWords), Hint = L.KeptWordsHint };
            // As for a password that shows: neither the keyboard nor GreekReFlow changes the words in this box.
            words.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextVariationVisiblePassword;
            words.SetMinLines(5);
            words.Gravity = GravityFlags.Top;
            FrameLayout frame = new FrameLayout(this);
            frame.SetPadding(Dp(20), Dp(8), Dp(20), 0);
            frame.AddView(words);
            new AlertDialog.Builder(this).SetTitle(L.KeptWords)!.SetView(frame)!
                .SetPositiveButton(L.Save, (_, _) => Settings.KeptWords = words.Text!.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList())!
                .SetNegativeButton(L.Cancel, (_, _) => { })!.Show();
        }

        private void PickExcludedApps()
        {
            Intent launcher = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryLauncher)!;
            List<(string Name, string Package)> apps = PackageManager!.QueryIntentActivities(launcher, PackageManager.ResolveInfoFlags.Of(0L))!
                .Select(app => (Name: app.LoadLabel(PackageManager) ?? "", Package: app.ActivityInfo!.PackageName!))
                .Where(app => app.Package != PackageName).DistinctBy(app => app.Package)
                .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            HashSet<string> excluded = new HashSet<string>(Settings.ExcludedApps);
            new AlertDialog.Builder(this).SetTitle(L.ExcludedApps)!
                .SetMultiChoiceItems(apps.Select(app => app.Name).ToArray(), apps.Select(app => excluded.Contains(app.Package)).ToArray(), (_, e) =>
                {
                    if (e.IsChecked) excluded.Add(apps[e.Which].Package);
                    else excluded.Remove(apps[e.Which].Package);
                })!
                .SetPositiveButton(L.Save, (_, _) => Settings.ExcludedApps = excluded.ToList())!
                .SetNegativeButton(L.Cancel, (_, _) => { })!.Show();
        }

        // ---- Building blocks ----

        private int Dp(int size) => (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, size, Resources!.DisplayMetrics);

        private LinearLayout Column() => new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };

        private LinearLayout Card(LinearLayout page)
        {
            LinearLayout card = Column();
            GradientDrawable box = new GradientDrawable();
            box.SetColor(Surface);
            box.SetCornerRadius(Dp(14));
            box.SetStroke(Dp(1), Edge);
            card.Background = box;
            card.SetPadding(Dp(16), Dp(12), Dp(16), Dp(12));
            page.AddView(Spaced(card, 8));
            return card;
        }

        private void Heading(LinearLayout page, string text)
        {
            TextView heading = Label(text, 12, Muted, bold: true);
            heading.SetPadding(Dp(4), 0, 0, 0);
            page.AddView(Spaced(heading, 20));
            heading.AccessibilityHeading = true;
        }

        private TextView Label(string text, int size, Color color, bool bold = false)
        {
            TextView label = new TextView(this) { Text = text, TextSize = size };
            label.SetTextColor(color);
            label.SetLineSpacing(0, 1.15f);
            if (bold) label.SetTypeface(null, TypefaceStyle.Bold);
            return label;
        }

        private View Spaced(View view, int above)
        {
            view.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(above) };
            return view;
        }

        private Button Button(string text, Action click, bool filled)
        {
            Button button = new Button(this) { Text = text, TextSize = 15, StateListAnimator = null };
            button.SetAllCaps(false);
            GradientDrawable shape = new GradientDrawable();
            shape.SetCornerRadius(Dp(22));
            if (filled) shape.SetColor(Accent);
            else shape.SetStroke(Dp(1), Edge);
            button.SetTextColor(filled ? Color.White : Ink);
            button.Background = new RippleDrawable(ColorStateList.ValueOf(Color.Argb(60, 128, 128, 128)), shape, null);
            button.SetPadding(Dp(16), 0, Dp(16), 0);
            button.Click += (_, _) => click();
            return button;
        }

        private void Option(LinearLayout card, string title, string detail, bool on, Action<bool> set)
        {
            Switch toggle = new Switch(this) { Checked = on };
            Row(card, title, detail, toggle, () =>
            {
                toggle.Checked = !toggle.Checked;
                set(toggle.Checked);
            });
        }

        /// <summary>A line of a card; a tap anywhere on it counts, and a screen reader hears it as one thing.</summary>
        private void Row(LinearLayout card, string title, string? detail, CompoundButton? control, Action click, bool strong = false)
        {
            LinearLayout row = new LinearLayout(this) { Clickable = true, Focusable = true };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetMinimumHeight(Dp(52));
            row.SetPadding(0, Dp(6), 0, Dp(6));
            LinearLayout texts = Column();
            texts.AddView(Label(title, strong ? 18 : 16, Ink, bold: strong));
            if (detail != null) texts.AddView(Label(detail, 13, Muted));
            row.AddView(texts, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
            if (control != null)
            {
                control.Clickable = control.Focusable = false;
                control.Id = View.GenerateViewId();
                control.SetPadding(Dp(8), 0, 0, 0);
                row.AddView(control);
            }
            else row.AddView(Label("›", 22, Muted));
            row.Click += (_, _) => click();
            card.AddView(row);
        }
    }
}
