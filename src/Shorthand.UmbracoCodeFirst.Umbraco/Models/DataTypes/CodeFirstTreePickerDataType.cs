using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Models.DataTypes;

#pragma warning disable CS0618 // The multinode tree picker is deprecated in Umbraco 19, but writable models still map its UDI values
[UCFDataType("Code First Tree Picker", typeof(PropertyEditors.UmbracoEditors.ContentPicker))]
#pragma warning restore CS0618
[UCFFolderPath("CodeFirst")]
public partial class CodeFirstTreePickerDataType;
