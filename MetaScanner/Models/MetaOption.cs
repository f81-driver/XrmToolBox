namespace Formula81.XrmToolBox.Tools.MetaScanner.Models
{
    public class MetaOption
    {
        public int? Value { get; }
        public string Label { get; }
        public string Description { get; }
        public string Color { get; }

        /// <summary>A status reason that a record gets when it is set to its state without a status reason</summary>
        public bool IsDefaultStatus { get; }

        public MetaOption(int? value, string label, string description, string color, bool isDefaultStatus = false)
        {
            Value = value;
            Label = label;
            Description = description;
            Color = color;
            IsDefaultStatus = isDefaultStatus;
        }
    }
}
