using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Models.DataTypes;

[UCFDataType("Code First Document Picker", typeof(PropertyEditors.UmbracoEditors.DocumentPicker))]
[UCFFolderPath("CodeFirst")]
public partial class CodeFirstDocumentPickerDataType;
