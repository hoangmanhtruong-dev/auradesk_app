# OmniWidget UI rebuild brief

## Goal

Rebuild the visible WPF UI into a polished, cohesive Windows 11 desktop experience inspired by iOS bento widget grids. This is a Microsoft Store app, so keep Windows window behavior, keyboard access, legibility, licensing flows, and Store identity. Do not clone iOS chrome or claim Apple affiliation.

## Art direction

- Warm off-white or very dark ink surfaces, vivid but restrained cobalt/coral/lime accents, generous spacing, large rounded cards, strong type hierarchy, subtle 1 px borders. No emoji as primary navigation icons. Use simple vector glyphs or text symbols that render reliably in Segoe Fluent Icons.
- Bento composition: asymmetrical cards with deliberate 1x1/2x1/2x2 rhythms and a 12 DIP gap. Dashboard cards can be larger than desktop widget sizes. Desktop widget windows must retain the standard DIP sizes in AGENTS.md.
- A centered Dynamic Island-inspired capsule at the top of the Dashboard, used for live state and quick actions: active widget count, Gaming Mode state, Ghost Mode shortcut, and a clear shortcut to active widgets. It must be functional and accessible, not just decoration. No continuous animations or polling added for this.
- Replace the dense left sidebar with a compact navigation rail or another clear, modern layout. Keep all five tabs: Explore Packs, Active Widgets, Data Editor, Makeover, Settings.
- Store catalog: show six packs as readable bento cards with explicit free/unlocked/preview status and existing unlock/trial actions. Make the four live widgets prominent. Never represent a stub/demo as usable.
- Active widgets: preview/status/toggle controls in an intentional bento grid, with Ghost Mode discoverable.
- Data editor: preserve all deadline and student schedule fields, validation, save/delete actions, and lists. Improve hierarchy and whitespace.
- Makeover: preserve preset cards and apply actions. Settings: preserve startup and relevant current controls.
- Redesign the four implemented desktop widget views (Digital Clock, Lunar Calendar, Deadline Countdown, Student Schedule) to match the new visual system. Keep all bound values and usable information at their constrained DIP sizes.

## Engineering constraints

- Read and follow AGENTS.md. This is a UI rebuild, not a new widget, so do not invoke the create-new-widget workflow unless you actually add a new widget.
- Keep the six project boundaries. Put shared design tokens/styles in OmniWidget.UI, Dashboard in OmniWidget.App, and widget views in OmniWidget.Packs. Preserve all existing behavior, bindings, commands, pack IDs, license and trial flows, tray, desktop pinning, window styles, DPI, and gaming freeze.
- WPF does not support WinUI x:Bind. Keep the existing working WPF bindings; do not introduce a fake x:Bind migration. Use CommunityToolkit.Mvvm for new view model state if needed.
- No extra packages or remote images. No continuously running visual effects. Reuse lightweight WPF drawing/brushes. Add accessibility names and sensible focus/contrast where appropriate.
- Fix visible Vietnamese mojibake in touched UI text. Preserve proper UTF-8.
- Ensure the UI remains usable at 940x640 and common 100%, 125%, 150%, 200% scaling.
- Build `OmniWidget.sln` and resolve all errors. Do not stop at a mockup. Report changed files, interactions preserved, and any limitations.
