namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    /// <summary>
    /// Builds a <c>new T(...)</c> expression that is written with one named argument per line,
    /// so the generated code stays readable when it is inspected while debugging.
    /// </summary>
    private sealed class ConstructorCall {
        private readonly List<(string Name, Action<IndentedStringBuilder> Write)> _arguments = [];
        private readonly string _typeName;

        public ConstructorCall(string typeName) {
            _typeName = typeName;
        }

        /// <summary>Adds an argument that is always written.</summary>
        public ConstructorCall Argument(string name, string value) {
            _arguments.Add((name, builder => builder.Append(value)));
            return this;
        }

        /// <summary>
        /// Adds an argument unless it equals the parameter's default value, in which case it is
        /// left out to keep the generated code short.
        /// </summary>
        public ConstructorCall OptionalArgument(string name, string value, string defaultValue = "null") {
            return value == defaultValue ? this : Argument(name, value);
        }

        /// <summary>Adds a nested constructor call, or nothing when <paramref name="value"/> is null.</summary>
        public ConstructorCall OptionalArgument(string name, ConstructorCall? value) {
            if(value is not null) {
                _arguments.Add((name, value.WriteTo));
            }

            return this;
        }

        /// <summary>Adds a collection expression with one item per line, each preceded by its comments.</summary>
        public ConstructorCall ListArgument(string name, IReadOnlyList<CommentedConstructorCall> items) {
            _arguments.Add((name, builder => WriteList(builder, items)));
            return this;
        }

        public void WriteTo(IndentedStringBuilder builder) {
            builder.Append("new ");
            builder.Append(_typeName);
            builder.Append("(");
            if(_arguments.Count == 0) {
                builder.Append(")");
                return;
            }

            builder.AppendLine();
            builder.Indent++;
            for(var index = 0; index < _arguments.Count; index++) {
                var (name, write) = _arguments[index];
                builder.Append(name);
                builder.Append(": ");
                write(builder);
                if(index < _arguments.Count - 1) {
                    builder.AppendLine(",");
                }
            }

            builder.Append(")");
            builder.Indent--;
        }

        private static void WriteList(IndentedStringBuilder builder, IReadOnlyList<CommentedConstructorCall> items) {
            if(items.Count == 0) {
                builder.Append("[]");
                return;
            }

            builder.AppendLine("[");
            builder.Indent++;
            for(var index = 0; index < items.Count; index++) {
                if(index > 0) {
                    builder.AppendLine();
                }

                items[index].WriteTo(builder);
                builder.AppendLine(",");
            }

            builder.Indent--;
            builder.Append("]");
        }
    }

    private sealed class CommentedConstructorCall {
        private readonly IReadOnlyList<string> _comments;
        private readonly ConstructorCall _call;

        public CommentedConstructorCall(IReadOnlyList<string> comments, ConstructorCall call) {
            _comments = comments;
            _call = call;
        }

        public void WriteTo(IndentedStringBuilder builder) {
            foreach(var comment in _comments) {
                builder.Append("// ");
                builder.AppendLine(comment);
            }

            _call.WriteTo(builder);
        }
    }
}
