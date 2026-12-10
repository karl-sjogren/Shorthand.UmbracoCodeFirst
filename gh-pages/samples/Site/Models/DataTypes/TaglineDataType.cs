using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.Metadata;

namespace MySite.Models.DataTypes;

// <snippet:suggestions-editor>
// The Suggestions property editor in wwwroot/App_Plugins/Suggestions, described the same way as the
// built-in editors in UmbracoEditors.
public static class SuggestionsEditor {
    // propertyEditorSchemaAlias in umbraco-package.json: a built-in schema that stores a string.
    public const string Alias = "Umbraco.Plain.String";

    // The alias of the propertyEditorUi extension.
    public const string UiAlias = "My.PropertyEditorUi.Suggestions";

    // One property per setting in the manifest; the property names are written camelCased.
    public class Configuration : CodeFirstEditorConfigurationDefinition {
        public string? Placeholder { get; set; }

        public int? MaxChars { get; set; }
    }
}
// </snippet:suggestions-editor>

// <snippet:tagline-data-type>
[UCFDataType("Tagline", typeof(SuggestionsEditor), typeof(TaglineConfiguration))]
[UCFFolderPath("My Site")]
public partial class TaglineDataType;

public sealed class TaglineConfiguration : SuggestionsEditor.Configuration {
    public TaglineConfiguration() {
        Placeholder = "One line that makes people read the post";
        MaxChars = 120;
    }
}
// </snippet:tagline-data-type>
