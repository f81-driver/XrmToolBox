namespace Formula81.XrmToolBox.Tools.MetaScanner.Models
{
    public class MetaProperty
    {
        public string Name { get; }
        public string Value { get; }
        public bool IsCopyable { get; }

        /// <summary>The unformatted value when Value is only a one line rendering of it, such as the XML of a formula definition</summary>
        public string RawValue { get; }

        /// <summary>Shown on one line, cut off with an ellipsis</summary>
        public bool IsSingleLine => RawValue != null;

        /// <summary>What Copy Value puts on the clipboard</summary>
        public string CopyValue => RawValue ?? Value;

        public MetaProperty(string name, string value, bool isCopyable = true, string rawValue = null)
        {
            Name = name;
            Value = value;
            IsCopyable = isCopyable;
            RawValue = rawValue;
        }
    }
}
