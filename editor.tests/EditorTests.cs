using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using System.Xml.Linq;
using Avalonia.Media;

[assembly: AvaloniaTestApplication(typeof(Ziopuzzle.CustomButton.Editor.Tests.TestApp))]
namespace Ziopuzzle.CustomButton.Editor.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<EditorApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
public class EditorTests
{
    [AvaloniaTest] public void EditorValidatesBindingsUsingSharedDefaultsAndLocalOverrides()
    {
        var w = new EditorWindow("<text id='label'>Title</text>", """{"local":"#abc"}""", testing: true,
            channelValues: DataHub.ParseValues("""{"live":"#def"}"""),
            sharedValues: DataHub.ParseValues("""{"local":"invalid","live":"invalid","global":"invalid"}"""));
        w.Show(); Flush(w);
        try
        {
            foreach (var key in new[] { "local", "live", "global" })
            {
                Find<TextBox>(w, "field_color").Text = "{{" + key + "}}"; Flush(w);
                Assert.That(Find<TextBlock>(w, "warning_label").IsVisible, Is.EqualTo(key == "global"), key);
            }
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void FormattingDoesNotApplyOrPublishAnInvalidXmlDraft()
    {
        const string original = "<text id='title'>Original</text>";
        var messages = new List<string>();
        var w = new EditorWindow(original, "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            var tab = w.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(b => b.Content?.ToString() == "XML");
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            var input = Find<TextBox>(w, "xml");
            input.Text = "<text id='title' color='invalid'>Edited</text>";
            Click(w, w.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Format"));
            Assert.That(input.Text, Does.Contain("color=\"invalid\"").And.Contain("Edited"));
            Assert.That(w.LayoutXml, Is.EqualTo(original));
            Assert.That(Find<Button>(w, "discardXml").IsEnabled, Is.True);
            Thread.Sleep(300); Flush(w);
            Assert.That(messages, Is.Empty);
            Click(w, w.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Apply XML"));
            Assert.That(w.LayoutXml, Is.EqualTo(original));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("color").IgnoreCase);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void FollowingRepeatMarksInvalidModifierFieldsBeforePublishing()
    {
        const string original = "<scroll id='list' followKey='select'><repeat id='r' items='rows'><modifier id='frame' height='25%'/></repeat></scroll>";
        var messages = new List<string>();
        var w = new EditorWindow(original, """{"select":0,"rows":[]}""", true, messages.Add,
            channelValues: DataHub.ParseValues("""{"rows":[{"height":"25%"},{"height":"bad"}]}"""));
        w.Show(); Flush(w);
        try
        {
            Click(w, Find<Border>(w, "block_frame"));
            foreach (var (name, value) in new[] { ("height", "401%"), ("mainSize", "abc"), ("fill", "abc") })
            {
                Find<TextBox>(w, "field_" + name).Text = value; Flush(w);
                Assert.That(Find<TextBlock>(w, "warning_frame").IsVisible, Is.True);
                Assert.That(Find<TextBlock>(w, "label_" + name).Text, Does.StartWith("⚠"));
                Assert.That(w.LayoutXml, Is.EqualTo(original));
                Click(w, Find<Button>(w, "discardProperties"));
            }
            Assert.That(messages, Is.Empty);
            Find<TextBox>(w, "field_height").Text = "{{item.height}}"; Flush(w);
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("frame · height").And.Contain("cannot preview"));
            Find<TextBox>(w, "field_height").Text = "30%"; Flush(w);
            Assert.That(Find<TextBlock>(w, "warning_frame").IsVisible, Is.False);
            Assert.That(w.LayoutXml, Does.Contain("30%"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void DiscardIncompletePropertiesKeepsValidEditsAndTheirUndoHistory()
    {
        const string original = "<text id='title'>Original</text>";
        var w = new EditorWindow(original, "{}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(Find<Button>(w, "discardProperties").IsEnabled, Is.False);
            Find<TextBox>(w, "field_text").Text = "Updated"; Flush(w);
            var applied = w.LayoutXml;
            Assert.That(Find<Button>(w, "discardProperties").IsEnabled, Is.False);
            Find<TextBox>(w, "field_color").Text = "invalid"; Flush(w);
            Assert.That(Find<Button>(w, "discardProperties").IsEnabled, Is.True);
            Click(w, Find<Button>(w, "discardProperties"));
            Assert.That(w.LayoutXml, Is.EqualTo(applied));
            Assert.That(Find<TextBox>(w, "field_color").Text, Is.Empty);
            Assert.That(Find<Button>(w, "discardProperties").IsEnabled, Is.False);
            Click(w, Find<Button>(w, "undo"));
            Assert.That(w.LayoutXml, Is.EqualTo(original), "Discard must not add a second history step.");
            Click(w, Find<Button>(w, "redo"));
            Assert.That(w.LayoutXml, Is.EqualTo(applied));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void SentDraftKeepsBothPreviewWarningAndSaveGuidance()
    {
        var messages = new List<string>();
        var w = new EditorWindow("<rect id='shape'/>", """{"cover":"N/A"}""", true, messages.Add); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_color").Text = "{{= mixColor(cover, '#000000', 0.5)}}";
            Thread.Sleep(300); Flush(w);
            Assert.That(messages, Has.Count.EqualTo(1));
            Assert.That(Find<TextBlock>(w, "status").Text,
                Does.Contain("cannot preview").And.Contain("Changes sent to the draft").And.Contain("Save in Macro Deck"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void UndoAndRedoRecomputeTheWarningForTheRestoredLayout()
    {
        const string original = "<rect id='shape'/>";
        var messages = new List<string>();
        var w = new EditorWindow(original, "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_color").Text = "{{missingColor}}"; Flush(w);
            var bound = w.LayoutXml;
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("cannot preview"));
            Assert.That(Find<Button>(w, "undo").IsEnabled, Is.True);
            Find<Button>(w, "undo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Assert.That(w.LayoutXml, Is.EqualTo(original));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Not.Contain("cannot preview"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("Save in Macro Deck"));
            Assert.That(Find<Button>(w, "redo").IsEnabled, Is.True);
            Find<Button>(w, "redo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Assert.That(w.LayoutXml, Is.EqualTo(bound));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("cannot preview"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void UndoCanRestoreALegacyInvalidLayoutAndReportItsPreviewError()
    {
        const string original = "<rect id='shape' color='invalid'/>";
        var messages = new List<string>();
        var w = new EditorWindow(original, "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_color").Text = "#ffffff"; Flush(w);
            Assert.That(Find<Button>(w, "undo").IsEnabled, Is.True);
            Find<Button>(w, "undo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Assert.That(w.LayoutXml, Is.EqualTo(original));
            Assert.That(Find<TextBlock>(w, "status").Text,
                Does.Contain("Cannot preview this layout").And.Contain("Save in Macro Deck"));
            Assert.That(Find<Button>(w, "redo").IsEnabled, Is.True);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void InvalidXmlCanBeDiscardedWithoutLeavingTheXmlTab()
    {
        const string original = "<stack id='root'/>";
        var w = new EditorWindow(original, "{}", true); w.Show(); Flush(w);
        try
        {
            var tabs = w.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().ToArray();
            var xmlTab = tabs.Single(b => b.Content?.ToString() == "XML");
            var guiTab = tabs.Single(b => b.Content?.ToString() == "GUI");
            xmlTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Find<TextBox>(w, "xml").Text = "<stack";
            guiTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Assert.That(xmlTab.IsChecked, Is.True);
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("Discard XML changes"));
            Click(w, Find<Button>(w, "discardXml"));
            Assert.That(Find<TextBox>(w, "xml").Text, Is.EqualTo(original));
            Assert.That(Find<Button>(w, "discardXml").IsEnabled, Is.False);
            guiTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Assert.That(guiTab.IsChecked, Is.True);
            Assert.That(Find<Button>(w, "undo").IsEnabled, Is.False);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public async Task DisconnectedUnsentDraftRequiresAnExplicitCloseDecision()
    {
        var messages = new List<string>();
        var w = new EditorWindow("<rect id='shape'/>", "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            w.Disconnect();
            Find<TextBox>(w, "field_color").Text = "#123456"; Flush(w);
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("disconnected").And.Contain("not sent"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Not.Contain("Save in Macro Deck"));
            Assert.That(Find<Button>(w, "copyXml").IsVisible, Is.True);
            w.Close(); Flush(w);
            Assert.That(w.IsVisible, Is.True);
            var dialog = w.OwnedWindows.Single();
            Assert.That(dialog.Title, Is.EqualTo("Recover unsent changes"));
            PressDialogButton(dialog, "cancelRecovery"); await Task.Yield(); Flush(w);
            Assert.That(w.IsVisible, Is.True);
            Assert.That(w.LayoutXml, Does.Contain("#123456"));
            Assert.That(messages, Is.Empty);
            w.Close(); Flush(w);
            PressDialogButton(w.OwnedWindows.Single(), "discardRecovery"); await Task.Yield(); Flush(w);
            Assert.That(w.IsVisible, Is.False);
        }
        finally { CloseEditorAndDialogs(w); }
    }

    [AvaloniaTest] public async Task ConflictRequiresRecoveryEvenWhenTheLastSendAlreadyUpdatedTheLocalBasis()
    {
        var messages = new List<string>();
        var w = new EditorWindow("<rect id='shape'/>", "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_color").Text = "#123456";
            Thread.Sleep(300); Flush(w);
            Assert.That(messages, Has.Count.EqualTo(1));
            w.Conflict();
            w.Close(); Flush(w);
            Assert.That(w.IsVisible, Is.True);
            Assert.That(w.OwnedWindows.Single().Title, Is.EqualTo("Recover unsent changes"));
            PressDialogButton(w.OwnedWindows.Single(), "cancelRecovery"); await Task.Yield(); Flush(w);
            Find<TextBox>(w, "field_width").Text = "60%"; Flush(w);
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("layout changed").And.Contain("not sent"));
            Assert.That(w.Title, Does.Contain("Conflict"));
        }
        finally { CloseEditorAndDialogs(w); }
    }

    [AvaloniaTest] public async Task RecoveryRequiresResolvingIncompletePropertiesBeforeCopyingAndClosing()
    {
        var w = new EditorWindow("<text id='title'>Original</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            w.Disconnect();
            Find<TextBox>(w, "field_text").Text = "Updated";
            Find<TextBox>(w, "field_color").Text = "invalid"; Flush(w);
            w.Close(); Flush(w);
            var pending = w.OwnedWindows.Single();
            Assert.That(pending.Title, Is.EqualTo("Unapplied input"));
            pending.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Cancel")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Yield(); Flush(w);
            Assert.That(Find<TextBox>(w, "field_color").Text, Is.EqualTo("invalid"));
            w.Close(); Flush(w);
            pending = w.OwnedWindows.Single();
            pending.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Discard")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Yield(); Flush(w);
            var recovery = w.OwnedWindows.Single();
            Assert.That(recovery.Title, Is.EqualTo("Recover unsent changes"));
            Assert.That(Find<TextBox>(w, "field_text").Text, Is.EqualTo("Updated"));
            Assert.That(Find<TextBox>(w, "field_color").Text, Is.Empty);
            PressDialogButton(recovery, "cancelRecovery"); await Task.Yield(); Flush(w);
            Assert.That(w.IsVisible, Is.True);
        }
        finally { CloseEditorAndDialogs(w); }
    }

    private static void PressDialogButton(Window dialog, string name)
        => dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void CloseEditorAndDialogs(EditorWindow window)
    {
        window.HostClosed = true;
        foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
        window.Close();
    }

    [AvaloniaTest] public void DataNameSelectionReplacesBindingWithLiteralName()
    {
        var w = new EditorWindow("<scroll id='s' followKey='{{old}}'><repeat id='r' items='rows'/></scroll>", "{\"rows\":[],\"target\":4}", true);
        w.Show(); Flush(w);
        try
        {
            var button = Find<Button>(w, "select_followKey");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var option = button.ContextMenu!.Items.Cast<MenuItem>().Single(i => i.Header?.ToString() == "target");
            option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.That(Find<TextBox>(w, "field_followKey").Text, Is.EqualTo("target"));
            Assert.That(w.OwnedWindows, Is.Empty);
            button.ContextMenu.Close();
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void SegmentedValueMenuTracksTheCurrentSelectionFormat()
    {
        const string xml = "<segmented id='mode'><text id='off'>Off</text><text id='autoLabel' segmentId='auto'>Automatic</text></segmented>";
        var w = new EditorWindow(xml, "{}", true);
        w.Show(); Flush(w);
        try
        {
            var mode = Find<TextBox>(w, "field_valueMode");
            Assert.That(mode.Watermark, Is.EqualTo("index"));
            void Choose(string label)
            {
                var button = Find<Button>(w, "select_value");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var option = button.ContextMenu!.Items.Cast<MenuItem>().Single(i => i.Header?.ToString() == label);
                option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                button.ContextMenu.Close(); Flush(w);
            }
            Choose("1 · auto");
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("value")!.Value, Is.EqualTo("1"));
            mode.Text = "wrong"; Flush(w);
            Assert.That(Find<TextBlock>(w, "label_valueMode").Text, Does.StartWith("⚠"));
            mode.Text = "id"; Flush(w);
            Choose("auto");
            var selected = XElement.Parse(w.LayoutXml);
            Assert.That(selected.Attribute("valueMode")!.Value, Is.EqualTo("id"));
            Assert.That(selected.Attribute("value")!.Value, Is.EqualTo("auto"));
            Assert.That(Find<TextBlock>(w, "warning_mode").IsVisible, Is.False);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void SegmentIdIsScopedToChoicesAndDuplicateWarningsFollowTheEditedChoice()
    {
        const string xml = "<segmented id='mode' valueMode='id' value='off'><text id='off'>Off</text><text id='autoLabel' segmentId='auto'>Automatic</text></segmented>";
        var w = new EditorWindow(xml, "{}", true);
        w.Show(); Flush(w);
        try
        {
            Assert.That(w.GetVisualDescendants().Any(c => c.Name == "field_segmentId"), Is.False);
            Click(w, Find<Border>(w, "block_off"));
            var field = Find<TextBox>(w, "field_segmentId");
            Assert.That(w.GetVisualDescendants().Any(c => c.Name == "insert_segmentId"), Is.False);
            field.Text = "auto"; Flush(w);
            Assert.That(Find<TextBlock>(w, "label_segmentId").Text, Does.StartWith("⚠"));
            Assert.That(Find<TextBlock>(w, "warning_off").IsVisible, Is.True);
            Assert.That(w.LayoutXml, Is.EqualTo(xml));
            field.Text = "disabled"; Flush(w);
            Assert.That(Find<TextBlock>(w, "warning_off").IsVisible, Is.False);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("value")!.Value, Is.EqualTo("disabled"));
            Assert.That(XElement.Parse(w.LayoutXml).Element("text")!.Attribute("segmentId")!.Value, Is.EqualTo("disabled"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void RepeatPropertiesAndItemSuggestionsAreEditable()
    {
        var w = new EditorWindow("<repeat id='rows' items='items' itemKey='id'><text id='label'>{{item.title}}</text></repeat>",
            "{\"items\":[{\"id\":\"a\",\"title\":\"Song\"}]}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(Find<TextBox>(w, "field_items").Text, Is.EqualTo("items"));
            Assert.That(Find<TextBox>(w, "field_itemKey").Text, Is.EqualTo("id"));
            Assert.That(Find<Border>(w, "block_rows").BorderBrush!.ToString(), Is.EqualTo("#ff9874cf"));
            Click(w, Find<Border>(w, "block_label"));
            Click(w, Find<Button>(w, "insert_text"));
            var picker = w.OwnedWindows.Single();
            var choices = picker.GetVisualDescendants().OfType<ListBox>().Single().Items.Cast<ExpressionChoice>().ToArray();
            Assert.That(choices.Any(c => c.Group == "Repeated item" && c.First == "item.title"), Is.True);
            picker.Close(); Flush(w);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void FunctionPickerWorksWithoutDataAndPreservesTheSelection()
    {
        var w = new EditorWindow("<text id='label' size='{{= max(0, 1)}}'>Hello</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            var field = Find<TextBox>(w, "field_size");
            field.Focus(); field.SelectionStart = 8; field.SelectionEnd = 9;
            Click(w, Find<Button>(w, "insert_size"));
            var picker = w.OwnedWindows.Single();
            var list = picker.GetVisualDescendants().OfType<ListBox>().Single();
            Assert.That(((ExpressionChoice)list.SelectedItem!).Function, Is.EqualTo("floor"));
            Assert.That(picker.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Round down") == true), Is.True);
            picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Insert")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Flush(w);
            Assert.That(w.OwnedWindows, Has.Count.EqualTo(1));
            Assert.That(field.Text, Is.EqualTo("{{= max(floor(0), 1)}}"));
            var edit = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "expressionValue");
            Assert.That(edit.Text, Is.EqualTo("{{= max(floor(0), 1)}}"));
            Assert.That(picker.GetVisualDescendants().OfType<Button>().Any(b => b.Content?.ToString() == "OK"), Is.False);
            picker.Close();
            Flush(w);
            Assert.That(field.Text, Is.EqualTo("{{= max(floor(0), 1)}}"));
            Assert.That(field.SelectedText, Is.EqualTo("0"));
        }
        finally { foreach (var child in w.OwnedWindows.ToArray()) child.Close(); w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void OperatorPickerSearchesAndInsertsIntoAFormattedBinding()
    {
        var w = new EditorWindow("<text id='label'>{{value:F1}}</text>", "{\"value\":2}", true); w.Show(); Flush(w);
        try
        {
            var field = Find<TextBox>(w, "field_text");
            field.Focus(); field.SelectAll();
            Click(w, Find<Button>(w, "insert_text"));
            var picker = w.OwnedWindows.Single();
            var search = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Watermark != null);
            search.Text = "expr+expr"; Flush(w);
            var list = picker.GetVisualDescendants().OfType<ListBox>().Single();
            Assert.That(((ExpressionChoice)list.SelectedItem!).Label, Is.EqualTo("expr + expr"));
            picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Insert")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Flush(w);
            var edit = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "expressionValue");
            Assert.That(edit.Text, Is.EqualTo("{{= value + 1:F1}}"));
            Assert.That(edit.SelectedText, Is.EqualTo("value"));
            Assert.That(field.Text, Is.EqualTo(edit.Text));
        }
        finally { foreach (var child in w.OwnedWindows.ToArray()) child.Close(); w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public async Task ExpressionWindowEditsLiveAndWindowCloseKeepsChanges()
    {
        var sent = new List<string>();
        var w = new EditorWindow("<text id='label'>Original</text>", "{}", true, sent.Add); w.Show(); Flush(w);
        try
        {
            var field = Find<TextBox>(w, "field_text");
            field.Focus(); field.CaretIndex = 3;
            Click(w, Find<Button>(w, "insert_text"));
            var picker = w.OwnedWindows.Single();
            var edit = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "expressionValue");
            Assert.That(edit.CaretIndex, Is.EqualTo(3));
            Assert.That(picker.GetVisualDescendants().OfType<Button>().Where(b => b.Content is string).Select(b => b.Content),
                Does.Contain("Insert"));
            edit.Text = "Value {{= 20 + 3}}"; edit.Focus(); edit.SelectionStart = 10; edit.SelectionEnd = 12;
            var search = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Watermark != null);
            search.Focus(); search.Text = "floor"; Flush(w);
            picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Insert").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Flush(w);
            Assert.That(edit.Text, Is.EqualTo("Value {{= floor(20) + 3}}"));
            Assert.That(edit.SelectedText, Is.EqualTo("20"));
            Assert.That(field.Text, Is.EqualTo(edit.Text));
            Assert.That(w.LayoutXml, Does.Contain("floor(20)"));
            await Task.Delay(500); Flush(w);
            Assert.That(sent.Any(message => message.Contains("floor(20)")), Is.True, "Preview updates are sent while the expression window is open.");
            Assert.That(picker.GetVisualDescendants().OfType<Button>().Any(b => b.Content?.ToString() == "Cancel"), Is.False);
            picker.Close();
            Flush(w);
            Assert.That(field.Text, Is.EqualTo("Value {{= floor(20) + 3}}"));
            Assert.That(w.LayoutXml, Does.Contain("floor(20)"));
            Click(w, Find<Button>(w, "insert_text"));
            picker = w.OwnedWindows.Single();
            edit = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "expressionValue");
            edit.Text = "Manual edit";
            picker.Close();
            Flush(w);
            Assert.That(field.Text, Is.EqualTo("Manual edit"));
        }
        finally { foreach (var child in w.OwnedWindows.ToArray()) child.Close(); w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void UnavailableBindingCanBeAppliedAndThenCorrected()
    {
        var w = new EditorWindow("<rect id='shape'/>", "{\"cover\":\"N/A\"}", true); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_color").Text = "{{= mixColor(cover, '#000000', 0.5)}}"; Flush(w);
            Assert.That(w.LayoutXml, Does.Contain("mixColor"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("cannot preview"));
            Find<TextBox>(w, "field_color").Text = "#ff0000"; Flush(w);
            Assert.That(w.LayoutXml, Does.Contain("#ff0000"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Not.Contain("cannot preview"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void XmlWithMissingBindingCanBeApplied()
    {
        var w = new EditorWindow("<stack id='root'/>", "{}", true); w.Show(); Flush(w);
        try
        {
            var tab = w.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(b => b.Content?.ToString() == "XML");
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            Find<TextBox>(w, "xml").Text = "<text id='label' color='{{missingColor}}'>Hello</text>";
            Click(w, w.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Apply XML"));
            Assert.That(w.LayoutXml, Does.Contain("missingColor"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("cannot preview"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void PlaceholdersShowSafeDefaultsWithoutWritingThemOrOverridingStyleInheritance()
    {
        const string xml = "<text id='title'>Hello<style when='true' color='#ff0000'/></text>";
        var w = new EditorWindow(xml, "{}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(Find<TextBox>(w, "field_size").Watermark, Is.EqualTo("18%"));
            Assert.That(Find<TextBox>(w, "field_size").Text, Is.Empty);
            foreach (var name in new[] { "color", "role", "fill", "mainSize", "minSize", "sizeCap", "digits", "align" })
                Assert.That(Find<TextBox>(w, "field_" + name).Watermark, Is.Null, name);
            Assert.That(w.LayoutXml, Is.EqualTo(xml));
            Find<TextBox>(w, "field_text").Text = "Updated"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("size"), Is.Null);
            var condition = w.GetVisualDescendants().OfType<Expander>().Single(e => e.Header?.ToString()?.StartsWith("Condition 1:") == true);
            condition.IsExpanded = true; Flush(w);
            Assert.That(condition.GetVisualDescendants().OfType<TextBox>().All(t => t.Watermark == null), Is.True);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void TextContentIsGroupedAndPropertySectionsStartExpanded()
    {
        var w = new EditorWindow("<text id='title'>Hello</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            var sections = w.GetVisualDescendants().OfType<Expander>().Where(e => e.Name?.StartsWith("group_") == true).ToArray();
            Assert.That(sections.All(e => e.IsExpanded), Is.True);
            var content = Find<Expander>(w, "group_Content_and_data");
            Assert.That(content.GetVisualDescendants().OfType<TextBox>().Single().Name, Is.EqualTo("field_text"));
            Find<TextBox>(w, "field_text").Text = "Updated"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Value, Is.EqualTo("Updated"));
            content.IsExpanded = false; Flush(w);
            Click(w, Find<Button>(w, "undo"));
            Assert.That(Find<Expander>(w, "group_Content_and_data").IsExpanded, Is.False);
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void TrackpadPropertiesGroupAxesAndKeepIdentityFirst()
    {
        var w = new EditorWindow("<trackpad id='pad' interactive='true'/>", "{\"x\":50,\"y\":50}", true); w.Show(); Flush(w);
        try
        {
            var properties = (StackPanel)Find<ScrollViewer>(w, "propertiesScroll").Content!;
            Assert.That(properties.GetVisualDescendants().OfType<TextBox>().First().Name, Is.EqualTo("field_id"));
            var x = Find<Expander>(w, "group_X_axis");
            Assert.That(x.GetVisualDescendants().OfType<TextBox>().Select(t => t.Name), Is.EqualTo(new[] { "field_keyX", "field_leftValue", "field_rightValue", "field_stepX" }));
            var y = Find<Expander>(w, "group_Y_axis");
            Assert.That(y.GetVisualDescendants().OfType<TextBox>().Select(t => t.Name), Is.EqualTo(new[] { "field_keyY", "field_topValue", "field_bottomValue", "field_stepY" }));
            Find<TextBox>(w, "field_rightValue").Text = "200"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("rightValue")!.Value, Is.EqualTo("200"));
            if (Environment.GetEnvironmentVariable("CUSTOMBUTTON_PROPERTY_SCREENSHOT") is { } output)
            { using var frame = w.CaptureRenderedFrame(); frame!.Save(output); }
        }
        finally { w.HostClosed = true; w.Close(); }
    }

    [AvaloniaTest] public void InvalidInputCanBeDiscardedWithoutLosingValidHistory()
    {
        var w = new EditorWindow("<rect id='shape'/>", "{}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(Find<Button>(w, "undo").IsEnabled, Is.False);
            Find<TextBox>(w, "field_color").Text = "#ff0000";
            Find<TextBox>(w, "field_color").Text = "#00ff00";
            Find<TextBox>(w, "field_color").Text = "invalid"; Flush(w);
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("shape"));
            Click(w, Find<Button>(w, "undo"));
            Assert.That(w.LayoutXml, Does.Contain("#00ff00"));
            Assert.That(Find<TextBox>(w, "field_color").Text, Is.EqualTo("#00ff00"));
            Click(w, Find<Button>(w, "undo"));
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("color"), Is.Null);
            Click(w, Find<Button>(w, "redo"));
            Assert.That(w.LayoutXml, Does.Contain("#00ff00"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void DuplicateXmlSelectsTheOffendingLineAndKeepsTheValidLayout()
    {
        var w = new EditorWindow("<stack id='root'/>", "{}", true); w.Show(); Flush(w);
        try
        {
            var tab = w.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(b => b.Content?.ToString() == "XML");
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            var xml = Find<TextBox>(w, "xml");
            xml.Text = "<stack id='root'>\n  <text id='same'>A</text>\n  <bar id='same'/>\n</stack>";
            Click(w, w.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Apply XML"));
            Assert.That(Find<TextBlock>(w, "status").Text, Does.Contain("Duplicate ID").And.Contain("line 3"));
            Assert.That(xml.SelectedText, Does.Contain("bar id='same'"));
            Assert.That(w.LayoutXml, Is.EqualTo("<stack id='root'/>"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void SvgMarkupEditorPreservesBindingsAndCdata()
    {
        var w = new EditorWindow("<svg id='drawing'><![CDATA[<svg width='100' height='100'><circle r='20'/></svg>]]></svg>", "{\"color\":\"#ff0000\"}", true); w.Show(); Flush(w);
        try
        {
            var field = Find<TextBox>(w, "field_text");
            Assert.That(field.AcceptsReturn, Is.True);
            field.Text = "<svg width='100' height='100'><circle cx='50' cy='50' r='20' fill='{{color}}'/></svg>"; Flush(w);
            var node = XElement.Parse(w.LayoutXml);
            Assert.That(node.Nodes().OfType<XCData>(), Has.Exactly(1).Items);
            Assert.That(node.Value, Does.Contain("{{color}}"));
            Find<Expander>(w, "group_Advanced").IsExpanded = true; Flush(w);
            Find<TextBox>(w, "field_rasterSize").Text = "256"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("rasterSize")!.Value, Is.EqualTo("256"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void LineModeSwitchRemovesCompetingCoordinates()
    {
        var w = new EditorWindow("<line id='line' x1='10%' y1='50%' x2='90%' y2='50%'/>", "{}", true); w.Show(); Flush(w);
        try
        {
            Find<ComboBox>(w, "lineMode").SelectedIndex = 1; Flush(w);
            var node = XElement.Parse(w.LayoutXml);
            Assert.That(node.Attribute("x1"), Is.Null);
            Assert.That(node.Attribute("angle")!.Value, Is.EqualTo("0"));
            Find<TextBox>(w, "field_angle").Text = "-90"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("angle")!.Value, Is.EqualTo("-90"));
            Find<ComboBox>(w, "lineMode").SelectedIndex = 0; Flush(w);
            node = XElement.Parse(w.LayoutXml);
            Assert.That(node.Attribute("angle"), Is.Null);
            Assert.That(node.Attribute("x1")!.Value, Is.EqualTo("10%"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void RenameKeepsSelectedElementEditableAndSupportsUndo()
    {
        var w = new EditorWindow("<text id='title'>Hello</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_id").Text = "renamed";
            Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("id")!.Value, Is.EqualTo("renamed"));
            Find<TextBox>(w, "field_text").Text = "Updated"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Value, Is.EqualTo("Updated"));
            Click(w, Find<Button>(w, "undo"));
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("id")!.Value, Is.EqualTo("renamed"));
            Assert.That(XElement.Parse(w.LayoutXml).Value, Is.EqualTo("Hello"));
            Click(w, Find<Button>(w, "undo"));
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("id")!.Value, Is.EqualTo("title"));
            Find<TextBox>(w, "field_id").Text = "";
            Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("id")!.Value, Is.EqualTo("title"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void PickerBurstIsCoalescedAndDisconnectKeepsDraftOpen()
    {
        var messages = new List<string>();
        var w = new EditorWindow("<rect id='shape'/>", "{}", true, messages.Add); w.Show(); Flush(w);
        try
        {
            var color = Find<TextBox>(w, "field_color");
            for (var i = 0; i < 80; i++) color.Text = $"#{i:x2}0080";
            Assert.That(messages, Is.Empty, "Input must not publish once per picker event.");
            Thread.Sleep(300); Flush(w);
            Assert.That(messages, Has.Count.EqualTo(1));
            Assert.That(messages[0], Does.Contain("#4f0080"));
            color.Text = "#123456"; w.Disconnect(); Flush(w);
            Assert.That(w.IsVisible, Is.True);
            Assert.That(w.LayoutXml, Does.Contain("#123456"));
            Assert.That(w.Title, Does.Contain("Disconnected"));
            Assert.That(messages, Has.Count.EqualTo(1));
            var propertyScroll = Find<ScrollViewer>(w, "propertiesScroll");
            Assert.That(((Control)propertyScroll.Content!).Margin.Right, Is.GreaterThanOrEqualTo(20));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void AddMenuGroupsEveryComponentAndAddsEndpointLine()
    {
        var w = new EditorWindow("<stack id='root'/>", "{}", true); w.Show(); Flush(w);
        try
        {
            var add = w.GetVisualDescendants().OfType<Button>().First(b => b.Content?.ToString() == "＋ Add component");
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            var groups = add.ContextMenu!.Items.Cast<MenuItem>().ToArray();
            Assert.That(groups.Select(g => g.Header), Is.EqualTo(new[] { "Layout", "Text and time", "Images", "Shapes", "Data display", "Controls" }));
            var entries = groups.SelectMany(g => g.Items.Cast<MenuItem>()).ToArray();
            Assert.That(entries.Length, Is.EqualTo(31));
            Assert.That(entries.Select(e => e.Header).Distinct().Count(), Is.EqualTo(31));
            Assert.That(groups[0].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("↻ Repeat"));
            Assert.That(groups[0].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("↕ Scroll"));
            Assert.That(groups[2].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("▧ SVG"));
            Assert.That(groups[0].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("↻ Transform"));
            Assert.That(groups[2].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("☆ Icon"));
            Assert.That(groups[4].Items.Cast<MenuItem>().Select(e => e.Header), Does.Contain("◴ Gauge"));
            entries.Single(e => e.Header?.ToString() == "╱ Line").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Flush(w);
            var line = XElement.Parse(w.LayoutXml).Element("line")!;
            Assert.That(line.Attribute("x1")!.Value, Is.EqualTo("10%"));
            Assert.That(line.Attribute("x2")!.Value, Is.EqualTo("90%"));
            entries.Single(e => e.Header?.ToString() == "↕ Scroll").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Descendants("scroll").Single().Attribute("direction")!.Value, Is.EqualTo("vertical"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void ContextMenuCanWrapRootInLayer()
    {
        var w = new EditorWindow("<text id='title'>Title</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            var more = w.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "⋯");
            more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(w);
            more.ContextMenu!.Items.Cast<MenuItem>().Single(m => m.Header?.ToString() == "Wrap in layer").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Name.LocalName, Is.EqualTo("layer"));
            Assert.That(XElement.Parse(w.LayoutXml).Element("text")!.Value, Is.EqualTo("Title"));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void FontInputPublishesBindingsAndCanRestoreDefault()
    {
        var w = new EditorWindow("<text id='title'>Title</text>", "{\"face\":\"test-face\"}", true); w.Show(); Flush(w);
        try
        {
            var field = Find<TextBox>(w, "field_fontFace");
            field.Text = "{{face}}"; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("fontFace")?.Value, Is.EqualTo("{{face}}"));
            field.Text = ""; Flush(w);
            Assert.That(XElement.Parse(w.LayoutXml).Attribute("fontFace"), Is.Null);
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void DraftDescriptionsAndColourSwatchUpdateWithoutApplyingOrLosingFocus()
    {
        const string layout = "<rect id='shape' width='40%' color='#123456'><style when='value > 50' color='#ff0000'/></rect>";
        var w = new EditorWindow(layout, "{}", true); w.Show(); Flush(w);
        try
        {
            var width = Find<TextBox>(w, "field_width"); width.Focus(); width.Text = "70%"; Flush(w);
            var caption = Find<TextBlock>(w, "caption_shape");
            Assert.That(caption.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Last().Text, Does.Contain("70%"));
            Assert.That(width.IsFocused, Is.True);
            Assert.That(w.LayoutXml, Does.Contain("70%"), "Valid input must be published without applying.");
            width.Text = "invalid"; Flush(w);
            Assert.That(w.LayoutXml, Does.Contain("70%"), "Invalid input must preserve the last valid layout.");
            width.Text = "60%"; Flush(w);
            Assert.That(w.LayoutXml, Does.Contain("60%"));
            var expander = w.GetVisualDescendants().OfType<Expander>().Single(e => e.Header?.ToString()?.StartsWith("Condition 1:") == true);
            expander.IsExpanded = true; Flush(w);
            Find<TextBox>(w, "field_when").Text = "value > 80"; Flush(w);
            Assert.That(expander.Header, Is.EqualTo("Condition 1: value > 80"));
            var button = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "colour_color");
            var swatch = (Border)button.Content!;
            Assert.That(swatch.Bounds.Width, Is.GreaterThanOrEqualTo(28));
            Assert.That(swatch.Bounds.Height, Is.GreaterThanOrEqualTo(28));
            Click(w, button); Flush(w);
            Assert.That(button.Flyout!.IsOpen, Is.True);
            var picker = (ColorView)((Flyout)button.Flyout!).Content!;
            picker.Color = Avalonia.Media.Colors.Lime; Flush(w);
            Assert.That(w.GetVisualDescendants().OfType<TextBox>().First(b => b.Name == "field_color").Text, Is.EqualTo("#00ff00"));
            Assert.That(((Avalonia.Media.SolidColorBrush)swatch.Background!).Color, Is.EqualTo(Avalonia.Media.Colors.Lime));
            button.Flyout.Hide();
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void CardPaddingSelectsButActionButtonsAndDragStartDoNot()
    {
        var w = new EditorWindow(Layout, "{}", true); w.Show(); Flush(w);
        try
        {
            bool Selected(string id) => w.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.EndsWith(" · " + id) == true);
            var card = Find<Border>(w, "block_moving");
            // Top padding is outside the caption's hit area.
            var point = card.TranslatePoint(new Point(200, 3), w)!.Value;
            w.MouseDown(point, MouseButton.Left); w.MouseUp(point, MouseButton.Left); Flush(w);
            Assert.That(Selected("moving"), Is.True);
            Click(w, Find<Button>(w, "fold_target"));
            Assert.That(Selected("moving"), Is.True, "Folding a different block must not select it.");
            var target = Find<Border>(w, "block_target");
            var rightPadding = target.TranslatePoint(new Point(target.Bounds.Width - 2, target.Bounds.Height / 2), w)!.Value;
            w.MouseDown(rightPadding, MouseButton.Right); w.MouseUp(rightPadding, MouseButton.Right); Flush(w);
            Assert.That(Selected("moving"), Is.True);
            var grip = Find<Border>(w, "grip_target");
            var start = grip.TranslatePoint(new Point(5, 8), w)!.Value;
            w.MouseDown(start, MouseButton.Left); Flush(w);
            Assert.That(Selected("moving"), Is.True, "Grabbing a block must not change selection.");
            w.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None); w.MouseUp(start, MouseButton.Left);
            w.MouseDown(rightPadding, MouseButton.Left); w.MouseUp(rightPadding, MouseButton.Left); Flush(w);
            Assert.That(Selected("target"), Is.True, "Right padding must also select.");
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void DropFeedbackPaintsBluePixelsBeforeAfterAndInside()
    {
        var w = new EditorWindow(Layout, "{}", true); w.Show(); Flush(w);
        try
        {
            foreach (var y in new[] { .1, .9, .5 })
            {
                var grip = Find<Border>(w, "grip_moving"); var target = Find<Border>(w, "block_target");
                var from = grip.TranslatePoint(new Point(5, 8), w)!.Value;
                var to = target.TranslatePoint(new Point(60, target.Bounds.Height * y), w)!.Value;
                w.MouseDown(from, MouseButton.Left); w.MouseMove(to); Flush(w);
                var marker = Find<Border>(w, "dropIndicator");
                Assert.That(marker.IsVisible, Is.True);
                using var frame = w.CaptureRenderedFrame(); Assert.That(frame, Is.Not.Null);
                var sample = marker.TranslatePoint(new Point(y == .5 ? 1 : marker.Bounds.Width / 2, marker.Bounds.Height / 2), w)!.Value;
                var pixel = new PixelRect((int)(sample.X * w.RenderScaling), (int)(sample.Y * w.RenderScaling), 1, 1);
                var memory = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
                try
                {
                    frame!.CopyPixels(pixel, memory, 4, 4);
                    var bytes = new byte[4]; System.Runtime.InteropServices.Marshal.Copy(memory, bytes, 0, 4);
                    var bgra = frame.Format == Avalonia.Platform.PixelFormat.Bgra8888;
                    var blue = bytes[bgra ? 0 : 2]; var red = bytes[bgra ? 2 : 0];
                    Assert.That(blue, Is.GreaterThan(red + 80), "Drop marker must actually paint blue pixels; y=" + y);
                }
                finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(memory); }
                // Cancel without moving so every zone uses the same document.
                w.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None); w.MouseUp(to, MouseButton.Left); Flush(w);
            }
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    private const string Layout = "<stack id='root'><layer id='moving'><text id='child'>CPU</text></layer><stack id='target'><text id='other'>42%</text></stack></stack>";
    [AvaloniaTest] public void RgbaPickerRoundTripsAlphaAndEnglishUiPreservesUserText()
    {
        var w = new EditorWindow("<text id='t' color='#12345680'>Drawing</text>", "{}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(w.Title, Is.EqualTo("Custom Button — Layout editor"));
            var button = Find<Button>(w, "colour_color");
            var view = (ColorView)((Flyout)button.Flyout!).Content!;
            Assert.That(view.IsAlphaEnabled, Is.True);
            Assert.That(view.Color, Is.EqualTo(Color.FromArgb(128, 18, 52, 86)));
            view.Color = Color.FromArgb(64, 255, 0, 0); Flush(w);
            Assert.That(Find<TextBox>(w, "field_color").Text, Is.EqualTo("#ff000040"));
            Assert.That(XElement.Parse(w.LayoutXml).Value, Is.EqualTo("Drawing"));
            Find<TextBox>(w, "field_color").Text = "#0f08"; Flush(w);
            Assert.That(view.Color, Is.EqualTo(Color.FromArgb(136, 0, 255, 0)));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    private static T Find<T>(EditorWindow w, string name) where T : Control => w.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
    private static void Flush(EditorWindow w) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
    private static void Click(EditorWindow w, Control c)
    {
        c.BringIntoView(); Flush(w);
        var p = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w)!.Value;
        w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Flush(w);
    }
    [AvaloniaTest] public void DragMovesTheCapturedContainerAndUndoRestoresItsChildren()
    {
        var w = new EditorWindow(Layout, "{\"value\":42}", true); w.Show(); Flush(w);
        try
        {
            var source = Find<Border>(w, "grip_moving"); var target = Find<Border>(w, "block_target");
            var from = source.TranslatePoint(new Point(5, 8), w)!.Value;
            var to = target.TranslatePoint(new Point(60, target.Bounds.Height - 2), w)!.Value;
            var offset = Find<ScrollViewer>(w, "blocksScroll").Offset;
            w.MouseDown(from, MouseButton.Left); Flush(w);
            Assert.That(Find<ScrollViewer>(w, "blocksScroll").Offset, Is.EqualTo(offset), "Pressing grip must not auto-scroll/select/rebuild.");
            w.MouseMove(to); w.MouseUp(to, MouseButton.Left); Flush(w);
            var doc = XElement.Parse(w.LayoutXml);
            Assert.That(doc.Elements().Select(n => (string?)n.Attribute("id")), Is.EqualTo(new[] { "target", "moving" }));
            Assert.That(doc.Elements().Last().Element("text")!.Value, Is.EqualTo("CPU"));
            Click(w, Find<Button>(w, "undo")); Assert.That(w.LayoutXml, Is.EqualTo(Layout));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void ColourEditorAndFoldRenderWithoutWindowsControls()
    {
        var w = new EditorWindow(Layout, "{}", true); w.Show(); Flush(w);
        try
        {
            Assert.That(w.GetVisualDescendants().OfType<Button>().Any(b => b.Name == "colour_background"), Is.True);
            Click(w, Find<Button>(w, "fold_moving"));
            Assert.That(w.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "block_child"), Is.False);
            Assert.That(w.LayoutXml, Is.EqualTo(Layout));
            Click(w, Find<Button>(w, "fold_moving"));
            Assert.That(Find<Border>(w, "block_child"), Is.Not.Null);
            var output = Environment.GetEnvironmentVariable("EDITOR_SNAPSHOT");
            if (output != null) { using var image = w.CaptureRenderedFrame(); Assert.That(image, Is.Not.Null); image!.Save(output); }
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void ScrollDuringDragCannotChangeTheCapturedIdentity()
    {
        var layout = "<stack id='root'>" + string.Concat(Enumerable.Range(0, 8).Select(i => $"<text id='t{i}'>Text</text>"))
            + "<layer id='moving'><text id='child'>Keep</text></layer><text id='target'>Target</text>"
            + string.Concat(Enumerable.Range(8, 12).Select(i => $"<text id='t{i}'>Text</text>")) + "</stack>";
        var w = new EditorWindow(layout, "{}", true); w.Show(); Flush(w);
        try
        {
            var s = Find<ScrollViewer>(w, "blocksScroll"); s.Offset = new Vector(0, 250); Flush(w);
            var grip = Find<Border>(w, "grip_moving"); var from = grip.TranslatePoint(new Point(6, 8), w)!.Value;
            w.MouseDown(from, MouseButton.Left); Flush(w);
            Assert.That(s.Offset.Y, Is.EqualTo(250));
            s.Offset = new Vector(0, 300); Flush(w);
            var target = Find<Border>(w, "block_target"); var to = target.TranslatePoint(new Point(60, target.Bounds.Height - 2), w)!.Value;
            w.MouseMove(to); w.MouseUp(to, MouseButton.Left); Flush(w);
            var doc = new LayoutDocument(w.LayoutXml);
            Assert.That(doc.Find("moving").ElementsBeforeSelf().Last().Attribute("id")!.Value, Is.EqualTo("target"));
            Assert.That(doc.Find("child").Parent, Is.SameAs(doc.Find("moving")));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
    [AvaloniaTest] public void AttributeEditingAndXmlKeepConditionsAndUndo()
    {
        var layout = "<text id='title' color='#ffffff'>CPU<style when='value > 80' color='#ff0000'/></text>";
        var w = new EditorWindow(layout, "{\"value\":42}", true); w.Show(); Flush(w);
        try
        {
            Find<TextBox>(w, "field_text").Text = "{{value}}%";
            Flush(w);
            var node = XElement.Parse(w.LayoutXml);
            Assert.That(node.Value, Is.EqualTo("{{value}}%"));
            Assert.That(node.Element("style")!.Attribute("color")!.Value, Is.EqualTo("#ff0000"));
            Click(w, Find<Button>(w, "undo")); Assert.That(w.LayoutXml, Is.EqualTo(layout));
        }
        finally { w.HostClosed = true; w.Close(); }
    }
}



