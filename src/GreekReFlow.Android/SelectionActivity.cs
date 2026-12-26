using Android.Content;
using Android.OS;
using GreekFlow.Core.SoftKeyboard;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>
    /// "GreekReFlow" in the menu of selected text, in any app: converts what is selected. Needs no permission, and
    /// stands in for double Shift: text the engine would leave alone changes language anyway, since the user asked.
    /// </summary>
    [Activity(Name = "io.github.jemangr.greekreflow.SelectionActivity", Label = "GreekReFlow", Exported = true, Theme = "@style/SeeThrough",
        ExcludeFromRecents = true, NoHistory = false)]
    [IntentFilter(new[] { Intent.ActionProcessText }, Categories = new[] { Intent.CategoryDefault }, DataMimeType = "text/plain")]
    public sealed class SelectionActivity : Activity
    {
        protected override async void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            string text = Intent?.GetCharSequenceExtra(Intent.ExtraProcessText) ?? "";
            bool readOnly = Intent?.GetBooleanExtra(Intent.ExtraProcessTextReadonly, false) ?? true;
            try
            {
                string converted = TextFollower.Convert(await Engines.CreateAsync(), text);
                if (converted == text) converted = LayoutTyping.Swap(text, null);
                if (!readOnly) SetResult(Result.Ok, new Intent().PutExtra(Intent.ExtraProcessText, converted));
                else
                {
                    (GetSystemService(ClipboardService) as ClipboardManager)!.PrimaryClip = ClipData.NewPlainText("GreekReFlow", converted);
                    Toast.MakeText(this, L.Copied + converted, ToastLength.Long)!.Show();
                }
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, L.LoadFailed + ex.Message, ToastLength.Long)!.Show();
            }
            Finish();
        }
    }
}
