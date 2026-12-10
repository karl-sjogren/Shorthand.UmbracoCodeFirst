using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.PropertyEditors;

namespace MyProject.Models;

// <snippet:editor-type>
[UCFDataType("Text", typeof(UmbracoEditors.TextBox))]
public partial class TextDataType;
// </snippet:editor-type>

// <snippet:typed-configuration>
[UCFDataType("Short Text", typeof(UmbracoEditors.TextBox), typeof(ShortTextConfiguration))]
public partial class ShortTextDataType;

public sealed class ShortTextConfiguration : UmbracoEditors.TextBox.Configuration {
    public ShortTextConfiguration() {
        MaxChars = 60;
        Placeholder = "Keep it short";
    }
}
// </snippet:typed-configuration>

// <snippet:explicit-editor-aliases>
[UCFDataType("Long Text", "Umbraco.TextArea", "Umb.PropertyEditorUi.TextArea")]
public partial class LongTextDataType;
// </snippet:explicit-editor-aliases>

// <snippet:configuration-json>
[UCFDataType("Summary", typeof(UmbracoEditors.TextArea), ConfigurationJson = """{ "rows": 4, "maxChars": 300 }""")]
public partial class SummaryDataType;
// </snippet:configuration-json>

// <snippet:constant-configuration>
[UCFDataType("Notes", typeof(UmbracoEditors.TextArea), typeof(NotesConfiguration))]
public partial class NotesDataType;

public static class NotesConfiguration {
    public const int Rows = 10;
    public const string Placeholder = "Write freely";
}
// </snippet:constant-configuration>

// <snippet:explicit-alias>
[UCFDataType("Page Title", typeof(UmbracoEditors.TextBox), Alias = "pageTitleText")]
[UCFFolderPath("Text/Titles")]
public partial class PageTitleDataType;
// </snippet:explicit-alias>

// <snippet:custom-schema-editor>
public static class ProductCodeEditor {
    // The alias of a DataEditor registered on the server, so not in the built-in editor catalog.
    public const string Alias = "My.ProductCode";
    public const string UiAlias = "My.PropertyEditorUi.ProductCode";
}

#pragma warning disable UCF108 // A custom schema; checked against the DataEditor's alias
[UCFDataType("Product Code", typeof(ProductCodeEditor))]
public partial class ProductCodeDataType;
#pragma warning restore UCF108
// </snippet:custom-schema-editor>

// <snippet:custom-editor-strings>
[UCFDataType(
    "Icon Picker",
    "Umbraco.Plain.String",
    "My.PropertyEditorUi.IconPicker")]
public partial class IconPickerDataType;
// </snippet:custom-editor-strings>
