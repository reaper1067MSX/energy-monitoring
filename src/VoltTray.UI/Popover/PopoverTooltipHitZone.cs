using VoltTray.UI.Models;

namespace VoltTray.UI.Popover;

public readonly record struct PopoverTooltipHitZone(ViewRect Bounds, string Text);
