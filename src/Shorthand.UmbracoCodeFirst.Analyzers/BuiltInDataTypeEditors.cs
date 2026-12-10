namespace Shorthand.UmbracoCodeFirst.Analyzers;

// Built-in Umbraco Data Types a property can reference by key, mapped to their editor so UCF109 can check them. In
// Umbraco 19 the single-item media pickers use the Single Media Picker, whose value is one MediaWithCrops, and the
// multiple ones the Media Picker, whose value is always an IEnumerable<MediaWithCrops>.
internal static class BuiltInDataTypeEditors {
    private const string _singleMediaPicker = "Umbraco.MediaPicker.Single";
    private const string _mediaPicker = "Umbraco.MediaPicker3";

    private static readonly Dictionary<Guid, string> _editors = new() {
        // Media Picker
        [new Guid("4309A3EA-0D78-4329-A06C-C80B036AF19A")] = _singleMediaPicker,
        // Multiple Media Picker
        [new Guid("1B661F40-2242-4B44-B9CB-3990EE2B13C0")] = _mediaPicker,
        // Image Media Picker
        [new Guid("AD9F0CF2-BDA2-45D5-9EA1-A63CFC873FD3")] = _singleMediaPicker,
        // Multiple Image Media Picker
        [new Guid("0E63D883-B62B-4799-88C3-157F82E83ECC")] = _mediaPicker,
    };

    public static string? GetEditorAlias(string? dataTypeKey) =>
        Guid.TryParse(dataTypeKey, out var key) && _editors.TryGetValue(key, out var editorAlias) ? editorAlias : null;
}
