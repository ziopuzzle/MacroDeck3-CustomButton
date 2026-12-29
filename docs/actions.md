# Actions and data updates

The plugin uses the public native action editor and plugin events; no host patch is required. Actions is the initial configuration tab. Empty flows are not generated automatically.

If an action edit is rejected, the editor restores the last valid actions and shows the reason. In Diagnostics, changing XML, Channel or Initial data JSON marks the previous results as stale. Use **Refresh diagnostics** to check the updated draft; the report and data list remain snapshots of the last check.

New display-data actions (including the structured editing actions below) use the widget's current Channel instead of the default `demo`, including inside loops and branches. Their Channel can still be edited. Pasted or duplicated actions retain explicit non-default channels. Changing the sidebar Channel also updates these actions when their channel exactly matches the previous sidebar value; other channels, variable expressions and other providers' actions remain unchanged.

## Edit arrays and objects (0.48.2)

The action list groups data editing first, then copying/export, and finally Show modal.

| Action | Fields and purpose |
| --- | --- |
| **Set display value** | Channel, Target, Value, Input format. Set a whole value, object property or array item. This extends the existing action; there is no separate Update data value action. |
| **Set display data from JSON** | Initialize or replace the entire Channel with a JSON object. |
| **Set shared display value** | Save one top-level key across all channels. Enter a shared data name, value and input format. Save **Integrations > Custom Button** settings once before first use (`{}` is sufficient). |
| **Insert array item** | Channel, Target array, Item to insert, Input format, optional Insert before index. Empty index appends; 0 inserts at the beginning. |
| **Remove display value** | Channel, Target, optional Store removed value in variable and variable scope. Remove a value, object property or array item. |

Actions created with the earlier experimental multi-field editor must be removed and added again. Old parameters are rejected to prevent editing the wrong target.

### One target field

All three single-target editing actions use the same notation:

| Target | Meaning |
| --- | --- |
| `volume` | The whole value |
| `settings.volume` | A property inside an object |
| `playlist[2]` | The third array item (indices start at 0) |
| `playlist[2].title` | A property of the third item |
| `playlist[idx].title` | The title of the item at the index stored in `idx` |
| `playlist[-1]` | The last array item; useful for popping a stack |
| `settings["a.b"]` | A literal property name containing a dot |

Target fields start empty; examples are help text, not prefilled data names. Quoted names use JSON string escaping. Existing exact top-level names take precedence: if a Channel contains a key literally named `settings.volume`, that key is selected. Use `["settings"].volume` to explicitly select the nested property instead. Legacy saved Set display value actions without an Input format parameter keep their original literal-name behavior.

Host variable bindings can supply part of a target (for example the index inside `playlist[...].title`). Insert the event's itemIndex using the host variable picker. These fields do not evaluate Custom Button XML functions.

### Using a display value as an array index

Since 0.49.3, enter `arr[idx]` directly in **Source target**. With the following data, `idx` is `2`, so the action reads the third item, the string `"3"`.

```json
{"arr":["1","2","3"],"idx":2}
```

- **Write display value to variable** writes the selected item to a Macro Deck variable. **Copy display value** copies it to a channel. For a source with brackets, set **Destination data name** to a plain name such as `selected`. Both actions read the array and index from the same source widget and channel, with live data overriding saved initial values.
- **Set display value**, **Insert array item** and **Remove display value** use live channel data for both the array and the index. In **Insert before index**, use `idx` without brackets. Positions range from `0` through the array length. Leave the field blank to append.
- The action looks up the index each time it runs. Use an integer or a numeric string representing an integer. `0` selects the first item, `-1` the last. A missing, fractional or out-of-range index fails the action before it writes anything.
- You can use a dotted property (`arr[state.idx]`) or an index at each level (`rows[row][column]`). An exact key such as `state.idx` takes precedence over a nested property. Quoted names such as `settings["idx"]` still select literal properties.

### Values and initialization

**Text / variable value** is the default and preserves the existing Set display value behavior, including whitespace. **JSON** accepts a number, boolean, null, quoted string, object or array, such as `42`, `true`, `{"title":"Song"}` or `[]`.

Editing actions operate on **live Channel data only**. They do not load a widget's saved Initial JSON and have no source-widget selector. Initialize editable arrays/objects with **Set display data from JSON** before editing them; sidebar Initial JSON alone is only a rendering fallback. No intermediate object or array is created implicitly. Set may create the final object property or a new top-level value. Insert requires an existing array.

For album colors, write color bindings as JSON strings, for example `"progressColor": "{{ vars.music_player_system_media_any_app_album_color }}"`. Since 0.48.9, **Set display data from JSON** also accepts unquoted property values that expand to a 3-, 4-, 6- or 8-digit hex color. Other malformed JSON still rejects the whole update and keeps the previous Channel data.

Changes notify renderers automatically and keep unrelated values. Missing targets, invalid JSON, out-of-range indices and payload-limit violations fail without changing the Channel. Removing an array item shifts later indices down. Removing a top-level live value may expose a value of the same name in a widget's rendering Initial JSON; deleting live data does not edit saved widget settings. Use JSON null with Set display value to explicitly override a fallback.

### Remove and store (pop)

Choose an existing writable Macro Deck variable in **Store removed value in variable**, or leave it empty to discard. **Which variable to write** selects widget-first, current script/automation-first or global scope; widget-first is the default. Strings remain text; arrays/objects become JSON text; null becomes empty text. The host converts to the destination variable's type.

For a stack, remove `playlist[-1]`; for a queue, remove `playlist[0]`. Write the removed value to a text variable, then reference that variable in following actions.

Variable writing happens before deletion. A rejected write leaves data unchanged. If the source array or the selected index changes while the write is pending, the variable may already contain the old value. The action then reports a failure and skips deletion. Avoid concurrent writers for a pop sequence.

### Repeated control example

Initialize the Channel using Set display data from JSON:

```json
{"playlist":[{"title":"First","enabled":0},{"title":"Second","enabled":0}]}
```

In the repeated control's event, use Set display value. Build the Target as `playlist[<event itemIndex>].enabled` using the host variable picker for the index, select JSON input, and bind Value to the event's value (Toggle uses 0/1). For text, target `playlist[<event itemIndex>].title` and use Text input.

Repeat aliases remain read-only; controls still need separate Channel keys for their direct binding. Indices in a sliced/transformed Repeat refer to the result, not the original array. Account for the slice offset when building the target.


## Event targets

New Custom Button events use **This widget** (`$self`), resolved by Macro Deck relative to the widget that owns the flow. Such event targets follow a copy or import without opening its configuration. When an existing button's settings are opened, its known Custom Button event targets matching its own ID are also converted to `$self`. Save the settings to apply the conversion; other widgets, other providers and unrelated conditions are preserved.

Use **Target this widget in all events** to retarget event widget-target fields, then save. Custom Button events use `$self`; other providers' widget targets use the current widget ID. Element IDs, variable filters and action parameters remain unchanged; events without widget targets are unaffected.

For older flows with concrete IDs, saving configuration records its owning widget ID in `configurationWidgetId`. After copying or importing such a widget, **open the destination configuration and save it**: event targets matching the recorded source ID are automatically retargeted. Custom Button targets become `$self`; other providers' targets receive the destination ID. References to other widgets remain unchanged. Older data without an owner ID cannot be safely inferred; use the bulk button or edit targets manually. This is a configuration-time correction: until the destination is saved, old concrete filters still refer to the source. References between multiple separately imported widgets are not remapped as a group.

An initial correction is published shortly after opening configuration, making the corrected draft available to the host's Save button without editing another field. The saved JSON is only changed when you save. Opening older data without an owner ID also makes the new ownership metadata available for saving.

Choose an input target, then select an event in **+ Add event**. The widget target is `$self` and component IDs are inserted automatically. Select **Other (updates and variables)** for Display update (1 second) or the standard Variable changed event. For the latter, select the variable to watch in the created flow. Identical event conditions are not added twice; existing actions are preserved.

Native Short Press, Long Press, Touch Start and Touch End flows are converted to Custom Button events targeting `$self`. Existing concrete self IDs are converted when settings are opened and saved; other concrete IDs remain unchanged unless copy correction or bulk retarget is applied. Save before testing. Previews do not publish press events. In automations without a widget owner, the host treats `$self` as an unset widget filter; select a concrete widget to restrict the event.

## Copy and export display data

Shared display values stay in the integration settings. Transfer actions copy only keys supplied by the source widget's initial JSON or live channel. This keeps destination widgets linked to future shared settings changes.

These actions combine the source Custom Button's **saved Initial JSON** with its current Channel data. Channel values override matching initial keys, including explicit null. Unsaved editor drafts are not read. Copying is a one-time operation, not a subscription.

**Initial JSON from widget** can normally stay empty: the action reads the widget running it, only if that widget's Channel matches Source channel. To copy defaults from another Custom Button, select it explicitly. An explicitly selected widget with a mismatching Channel or unavailable configuration fails instead of silently using a different source. With no matching source widget, only live Channel data is available (for example in a standalone script or modal-only Channel). Modal-local fallback JSON is not stored in widget settings and is not included automatically.

| Action | Behavior |
|---|---|
| Copy display value | Copies one effective value, including nested properties and array items such as `playlist[idx].title`. For plain sources, an empty Destination data name keeps the source name. Enter a destination name for sources with brackets. Other destination keys remain unchanged. |
| Copy display data | Copies all effective keys. Merge overwrites matching keys and keeps other destination keys; Replace removes other destination keys. The default is Merge. |
| Write display value to variable | Sets an existing writable Macro Deck variable using Source target, including nested properties and array items such as `settings.volume` or `playlist[-1].title`. Exact top-level names take precedence; use `["settings"].volume` to explicitly select a nested property. Select the destination variable name, not `{{ vars.name }}`. |

Channel copies preserve JSON strings, numbers, booleans, arrays, objects and null without converting their types. Arrays and objects are copied as whole values, not merged recursively. History is not copied; destination history follows the normal update rules. Missing keys or an empty/missing effective source fail without changing the destination. A limit-exceeding merge also fails without a partial update. Same-channel copying is supported, including copying a value to a different name.

New actions added inside Custom Button use the widget's Channel as the source. Set the destination explicitly. Changing the sidebar Channel or adopting a copied widget's automatic Channel updates matching source and destination references in that widget's transfer actions; unrelated channels are kept.

For variable writes, **Which variable to write** selects the destination; all options set the value. **Prefer this widget's variable; otherwise use global** checks the action owner's widget and then global variables. **Prefer the current script or automation's variable** checks the running script or automation first, then the owner widget, then global; this uses Macro Deck's execution context, including the called script for nested runs. **Use the global variable** bypasses local variables. Existing actions keep the widget-first default. These scopes refer to the action owner, not the source Channel. Local variables are created through Variables in the host action editor; they are separate from Custom Button initial JSON. No option searches other widgets. Variables must already exist; the action never creates them. Remove display value offers the same choices for its optional variable output; the scope is ignored if no output variable is selected.

To verify a copy independently of the drawing, open the receiving Custom Button's **Diagnostics**, press **Refresh diagnostics**, and check **Display data at last check**. Copied values appear as `live`; the sidebar's Initial JSON remains unchanged. The receiving XML must use the copied names (for example `{{volume}}`), and its Channel must match Destination channel exactly. Copies run once; they do not keep two channels synchronized automatically. A later data-update action can overwrite a copied value.

The host applies the destination variable's type and precision. Strings retain whitespace, numbers use JSON's invariant numeric notation, booleans become `true`/`false`, and JSON null becomes an empty string. Arrays/objects become JSON text; use a text variable for these. Empty or incompatible values may be rejected by a numeric variable. Read-only, missing and unavailable variables return the host's failure rather than reporting success.

Example: after a slider changes `volume` on Channel `player`, use Copy display value with source `player` / `volume` and destination `overlay` / `volume` to update a separate modal. To persist it in a Macro Deck variable, create a numeric variable named `saved_volume`, then use Write display value to variable with source `player` / `volume` and destination `saved_volume`.

## Automatic artwork color updates

To obtain color directly from an Image/SVG element, use [averageColorKey](images.md#average-color-in-xml). To share artwork color through Channel data or other widgets, use the host variable below.

Macro Deck exposes an album-color variable for each player (`music_player_<player key>_album_color`). Select the actual variable from Macro Deck's variable picker; player keys depend on player names and name collisions.

To follow color changes without configuring a periodic Custom Button action:

1. Add **Variable changed** for that album-color variable.
2. Use **Set display value** to write its value (`{{ vars.SELECTED_VARIABLE_NAME }}`) to your Channel's `artworkColor` data name.
3. Read the same variable on **Display activated** to initialize the button when it becomes visible.

The host refreshes this variable every two seconds. This reuses the host's refresh mechanism; it is not a push notification from the player. `InstancesChanged` in the SDK only reports changes to the player list.

Both the variable and XML artwork color extraction use the host's artwork-ID cache. If a provider replaces image bytes while retaining the same internal artwork ID, the host can keep returning the old color. Repeated requests do not bypass that cache. Beta.17's built-in WebNowPlaying implementation derives the artwork ID from a hash of the cover bytes; an unchanged external cover URL does not necessarily mean an unchanged internal artwork ID.

## Display a variable

1. Add a display update or variable-change event.
2. Add **Set display value**, or **Set display values (JSON)** for multiple values.
3. Match the action channel to the sidebar channel.
4. Use a data key such as `cpu_value` and a Macro Deck expression such as `{{ vars.cpu }}` as its value.
5. Read it in XML as `{{cpu_value}}` or use `key="cpu_value"` on a chart.
6. Save in Macro Deck and test on the client.

The update event runs approximately once per second while the real widget or its preview is displayed. Both views share a timer; closing the last view stops it. Avoid long-running work in frequent event flows because host action execution can overlap later events.

History records the latest numeric value each second, including unchanged values. It does not invent values for periods when the widget was hidden. Non-numeric/removed values clear the affected history. Initial JSON supplies fallback values for missing top-level live keys. Data and history are transient.

The old per-button script selectors are retired. Run scripts through a normal action inside the desired event.

Display-data actions now wake the renderer as soon as data arrives. For updates faster than one second, use a source/variable-change event rather than the periodic display event. See [event-driven updates](realtime.md).

See [component inputs](controls.md) for slider values, nested buttons and the media-control example.

