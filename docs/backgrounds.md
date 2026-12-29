# Widget backgrounds

With no background on the XML root, the widget uses `#1a1a1a`.
An explicit root background replaces this default; an active conditional style that sets
the root background also replaces it. No opaque default is painted behind that background.

```xml
<stack id="panel" background="transparent" justify="center" align="center">
  <text id="label" size="20%">Visible text</text>
</stack>
```

`#00000000` is another spelling for a fully transparent color. RGBA colors such as
`#ff000080` add a translucent tint over the client's underlying surface. Stacks, repeats
and scroll containers apply this tint directly to the background. Child text, images and
controls keep their own opacity. To fade the content as well, use the root's `opacity`
attribute. These settings affect only the widget.

Both `stack` and `layer` accept `background`. A root image or text can be wrapped in a
transparent stack/layer when the whole widget should have no default fill.
Child backgrounds do not remove the root's default: make the XML root transparent as well.

```xml
<layer id="panel" background="transparent">
  <style when="warning == 1" background="#ff000080" />
  <text id="label">{{title}}</text>
</layer>
```

Root background bindings use ordinary display data, such as `background="{{background}}"`.
Static and animated borders support transparent and translucent backgrounds.
For example, set `borderStyle="comet"` and `background="transparent"` on a root stack
to draw a moving outline over the deck background.

