using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Oyen;

/// The right-click menu. It only edits settings and reports that they changed.
sealed class TrayMenu : ContextMenuStrip
{
    readonly Settings _settings;
    readonly Action _changed;
    readonly List<Action> _refresh = new();
    readonly ToolStripMenuItem _pause;

    public TrayMenu(Settings settings, Action changed, Action pause, Action quit, Func<bool> getAutoStart, Action<bool> setAutoStart)
    {
        _settings = settings; _changed = changed;
        ShowItemToolTips = false;
        _pause = new ToolStripMenuItem("Pause", null, (_, _) => pause());
        Items.Add(_pause);
        Choice("Cat house", Settings.Homes.Select(s => (s, "")), () => settings.Home, v => settings.Home = v, setting: "Home");
        Items.Add(new ToolStripSeparator());
        Choice("Design", CatStyle.All.Select(s => (s.Name, s.About)), () => settings.Design, v => { settings.Design = v; settings.Coat = settings.Style().Coat.Name; }, v => Face(CatStyle.All.First(s => s.Name == v).InCoat(settings.Coat)), null, CatStyle.Animals[0].Name);
        Choice("Coat", CatStyle.All.SelectMany(s => s.Coats).Distinct().Select(c => (c.Name, "")), () => settings.Coat, v => settings.Coat = v, v => Face(settings.Style().InCoat(v)), v => settings.Style().Coats.Any(c => c.Name == v));
        Choice("Size", Settings.Sizes.Select(s => (s.Name, "")), () => settings.Size, v => settings.Size = v);
        Choice("Sounds", Settings.Volumes.Select(s => (s.Name, "")), () => settings.Sounds, v => settings.Sounds = v);
        Items.Add(new ToolStripSeparator());
        Toggle("Yarn ball", () => settings.Yarn, v => { settings.Yarn = v; changed(); });
        Choice("Yarn starts after", Settings.PlayDelays.Select(s => (s.Name, "")), () => settings.PlayDelay, v => settings.PlayDelay = v, setting: "PlayDelay");
        Choice("Yarn play time", Settings.PlayTimes.Select(s => (s.Name, "")), () => settings.PlayTime, v => settings.PlayTime = v, setting: "PlayTime");
        Toggle("Portal travel", () => settings.PortalTravel, v => { settings.PortalTravel = v; changed(); });
        Items.Add(new ToolStripSeparator());
        Toggle("Type along with me", () => settings.TypeAlong, v => { settings.TypeAlong = v; changed(); });
        Choice("Typing sound", Settings.Keyboards.Select(s => (s.Name, "")), () => settings.Keyboard, v => settings.Keyboard = v, setting: "Keyboard");
        Items.Add(new ToolStripSeparator());
        Toggle("Hide in fullscreen apps", () => settings.HideInFullscreen, v => { settings.HideInFullscreen = v; changed(); });
        Toggle("Start with Windows", getAutoStart, setAutoStart);
        Items.Add(new ToolStripSeparator());
        Items.Add("Quit", null, (_, _) => quit());
        Opening += (_, _) => Sync();
        Sync();
    }

    public bool Paused { set => _pause.Text = value ? "Resume" : "Pause"; }

    /// Brings ticks and pictures in line with the settings.
    public void Sync() { foreach (var r in _refresh) r(); }

    void Choice(string title, IEnumerable<(string Name, string About)> options, Func<string> get, Action<string> set, Func<string, Image> picture = null, Func<string, bool> offer = null, string lineBefore = null, string setting = null)
    {
        var parent = new ToolStripMenuItem(title) { Name = setting ?? title };
        foreach (var (name, about) in options)
        {
            if (name == lineBefore) parent.DropDownItems.Add(new ToolStripSeparator());
            var item = new ToolStripMenuItem(about == "" ? name : $"{name} ({about})") { Name = name, ImageScaling = ToolStripItemImageScaling.None };
            item.Click += (_, _) => { set(name); _changed(); };
            parent.DropDownItems.Add(item);
            _refresh.Add(() =>
            {
                item.Available = offer == null || offer(name);
                item.Checked = get() == name;
                if (picture == null || !item.Available) return;
                var old = item.Image;
                item.Image = picture(name);
                old?.Dispose();
            });
        }
        if (picture != null) { var strip = (ToolStripDropDownMenu)parent.DropDown; strip.ShowCheckMargin = true; strip.ImageScalingSize = new Size(32, 32); }
        Items.Add(parent);
    }

    void Toggle(string title, Func<bool> get, Action<bool> set)
    {
        var item = new ToolStripMenuItem(title) { Name = title };
        item.Click += (_, _) => { set(!item.Checked); Sync(); };
        _refresh.Add(() => item.Checked = get());
        Items.Add(item);
    }

    /// A small portrait of a sitting cat.
    public static Bitmap Face(CatStyle style, int size = 32)
    {
        using var canvas = new Canvas(size);
        using var painter = new CatPainter(style);
        painter.Paint(canvas, new Pose { Yaw = 1.2f, Sit = 1 }, size * 0.42f / (1 + 0.5f * style.Headroom), size / 2f, size * 0.85f);
        return canvas.Bitmap.Clone(new Rectangle(0, 0, size, size), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    }
}
