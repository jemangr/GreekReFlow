using Android.Content;
using Android.Service.QuickSettings;

// GreekReFlow for Android
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Droid
{
    /// <summary>The on/off tile in Quick Settings: what Shift+Space is on a computer.</summary>
    [Service(Name = "io.github.jemangr.greekreflow.PauseTile", Label = "GreekReFlow", Icon = "@drawable/icon_tile", Exported = true,
        Permission = "android.permission.BIND_QUICK_SETTINGS_TILE")]
    [IntentFilter(new[] { ActionQsTile })]
    public sealed class PauseTile : TileService
    {
        public override void OnStartListening()
        {
            base.OnStartListening();
            Show();
        }

        public override void OnClick()
        {
            base.OnClick();
            if (FixerService.IsRunning) Settings.Enabled = !Settings.Enabled;
            Show();
        }

        private void Show()
        {
            if (QsTile is not Tile tile) return;
            tile.State = !FixerService.IsRunning ? TileState.Unavailable : Settings.Enabled ? TileState.Active : TileState.Inactive;
            tile.UpdateTile();
        }
    }
}
