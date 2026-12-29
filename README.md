# MacroDeck3 Custom Button

<a href="https://macro-deck.app/store/net.ziopuzzle.custombutton">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://assets.macro-deck.app/branding/Open%20in%20the%20Macro%20Deck%20Store%20Badge%20Dark.png">
    <img alt="Open in the Macro Deck Store" src="https://assets.macro-deck.app/branding/Open%20in%20the%20Macro%20Deck%20Store%20Badge%20Light.png" height="56">
  </picture>
</a>

Build custom Macro Deck widgets with XML, templates and a native block editor. Display live data, draw shapes and graphs, and put several interactive buttons or sliders in one widget.

An independent plugin by ziopuzzle, not an official Macro Deck product. See [privacy and AI disclosure](docs/privacy.md) and [known limitations](docs/known-issues.md).

## Requirements and installation

- Requires **Macro Deck 3.1.2 or later**. The SDK, UI libraries and CLI are pinned to 3.1.2.
- For Macro Deck 3.0.0 through 3.1.1, select Custom Button **0.49.0** from the [Store's **Version** menu](https://docs.macro-deck.app/guide/concepts/) if it is available for your platform.
- Development requires **.NET 10 SDK** and **PowerShell 7**.
- Packaged builds require .NET 10 and ASP.NET Core 10 shared runtimes. The native editor and NuGet dependencies are included, but Microsoft runtimes are not. See [distribution details](docs/distribution.md).

Install Custom Button from the Macro Deck Store, or use **Integrations > Install from file** and select the `.macroDeckPlugin` package for your platform. Local builds are written to `artifacts/`.

Plugin ID: `net.ziopuzzle.custombutton`. Widget type: `net.ziopuzzle.custombutton::custom-button`.

Windows x64 is the current verification target. macOS and Linux builds are supported, but their on-device behavior still needs testing. See [platforms](docs/cross-platform.md).

## Get started

1. Add a Custom Button. Its sidebar **Channel** defaults to its widget ID; change it if you want multiple widgets to share data.
2. Open **Drawing**. Use **Open editor** for block editing, or the separate full-width **Choose a template** dropdown. Selecting a template replaces the drawing XML and initial JSON; it keeps the channel and action flows.
3. Open **Actions**. Select the whole button, an interactive component, or **Other (updates and variables)**, then choose an event to create it.
4. Add actions inside that event and save in Macro Deck. Test gestures on the actual client; the configuration preview does not execute press events.

For live values, add Display update (1 second) or the standard Variable changed event, then a **Set display value** action. Match its channel and data key to the drawing. Macro Deck evaluates `{{ vars.name }}` in the action; use `{{name}}` in XML to read the resulting display data.

```xml
<stack id="panel" padding="8%" gap="4%">
  <text id="title" size="12%">{{title}}</text>
  <text id="reading" size="25%" align="center">{{value:0}}%</text>
  <bar id="level" value="{{value}}" min="0" max="100" color="#54dfcc" />
</stack>
```

Initial data: `{"title":"CPU","value":42}`. Initial data supplies fallback values for top-level keys missing from the live Channel; it does not initialize the Channel. The sidebar keeps these keys visible while editing actions.

## Share colors and other values across widgets

Open **Integrations > Custom Button**, open its configuration and enter `{"themeAccent":"#54dfcc"}` in **Shared values (JSON)**. In a widget or modal, use `<text id="title" color="{{themeAccent}}">Music</text>`. Saving a different color updates open displays that use the shared value. New widgets and modals can use the same key on any channel, including after a restart.

For each top-level key, Custom Button uses the first value it finds in the **live channel**, the **widget or modal's initial JSON**, then the **shared settings**. An explicit JSON `null` also takes precedence. To restore the shared color for one widget, remove its local overrides. To clear all shared values, save `{}` in the integration settings.

To switch colors from a button or automation, save the integration settings once (an empty `{}` is enough). Add **Set shared display value**, enter `themeAccent` as **Shared data name** and `#54dfcc` or a variable binding as **Value**. The action saves that key in the same settings and updates open displays.

## Drawing and interaction

- Layout: `stack`, `layer`, `scroll`, `repeat`, modifiers and responsive layouts, with conditional styles, expressions and numeric formatting.
- Data: range bars, History Graph, clocks and time-based progress bars.
- [Action targets](docs/actions.md#using-a-display-value-as-an-array-index) can select array items by position (`arr[0]`) or by a display value (`arr[idx]`).
- Images: local files, HTTP/HTTPS URLs, installed Icon Packs and music-player artwork, with data bindings, opacity and crossfade. See [images](docs/images.md).
- Inline SVG supports shapes, paths, text and gradients with XML-safe variable bindings. Macro Deck can render the default size directly. See [variable SVG](docs/svg.md) for sizing and compatibility.
- Geometry: rectangles, circles, capsules, lines, paths, sectors and polygons.
- Input: independent press targets, sliders, dials, toggles, segmented controls, text fields and trackpads, with event shortcuts.
- Color: `#RGB`, `#RGBA`, `#RRGGBB`, `#RRGGBBAA` (alpha last), plus component opacity.

Lengths are fractions of the widget sizing basis: `0.2` and `20%` are equivalent. IDs start with a letter and contain at most 32 letters, digits, underscores or hyphens. IDs must be unique. Data text is not reinterpreted as XML. Escape literal XML characters such as `&` and `<`.

Numeric history is sampled approximately once per second while displayed, including repeated values. Display data is transient and shared by channel. Updating the source variable alone does not populate plugin data: connect a Set display value/JSON action. History holds up to 120 samples per key and is cleared when the plugin restarts.

XML accepts up to 65,536 characters, 512 elements (including styles), and 32 levels including the root. Generated output is checked separately: at most 2,000 nodes, 56 KiB of root JSON and JSON depth 26, reserving room for live-update envelopes. These are not interchangeable with XML depth. Data limits remain 64 keys per channel and 256 channels. HTML/CSS/JavaScript execution and arbitrary image uploads are not supported.

## Guides

- [Actions and updates](docs/actions.md)
- [Modal views](docs/modal.md)
- [Event-driven display updates](docs/realtime.md)
- [Calculations and duration formats](docs/expressions.md)
- [Value-change animation](docs/animation.md)
- [Interactive components and shortcuts](docs/controls.md)
- [Trackpad](docs/trackpad.md)
- [Native block editor](docs/block-editor.md)
- [Additional components](docs/components.md)
- [Shapes, expressions and alpha](docs/shapes.md)
- [Images](docs/images.md)
- [English-only text policy](docs/localization.md)
- [Templates](docs/templates.md)

## Build and verify

To check the plugin and editor locally without creating distribution packages, run

```powershell
dotnet build Ziopuzzle.CustomButton.slnx -c Release -warnaserror
dotnet test Ziopuzzle.CustomButton.slnx -c Release --no-build
```

Before publishing a GitHub release, push the intended commit and point the release tag at it. The [release workflow](.github/workflows/release.yml) checks that the tag matches the version in that commit's `src/manifest.json` before building the distribution packages.

If you need a local package, `./build.ps1` includes the plugin and editor for Windows x64. Use `./build.ps1 -AllPlatforms` for all five runtime targets. Local packages are written to `artifacts/`. See [public repository contents](docs/repository-content.md) for source and documentation policy.

## Release history

See [CHANGELOG.md](CHANGELOG.md) for changes in each release.
