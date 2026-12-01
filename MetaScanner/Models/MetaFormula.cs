using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Formula81.XrmToolBox.Tools.MetaScanner.Models
{
    public class MetaFormula
    {
        public string Kind { get; }
        public string RawDefinition { get; }
        public IReadOnlyList<MetaFormulaLine> Lines { get; }

        public string Header => $"{Kind} formula";
        public string Text => string.Join("\r\n", Lines.Select(mfl => mfl.ToString()));

        public MetaFormula(string kind, string rawDefinition, IReadOnlyList<MetaFormulaLine> lines)
        {
            Kind = kind;
            RawDefinition = rawDefinition;
            Lines = lines;
        }
    }

    public class MetaFormulaLine
    {
        private const int IndentWidth = 16;
        private const int KeywordWidth = 10;

        public int Indent { get; }
        public string Keyword { get; }
        public string Text { get; }

        /// <summary>Margin of the line in the view</summary>
        public Thickness IndentMargin => new Thickness(Indent * IndentWidth, 0, 0, 1);

        public MetaFormulaLine(int indent, string keyword, string text)
        {
            Indent = indent;
            Keyword = keyword;
            Text = text;
        }

        public override string ToString()
        {
            return new string(' ', Indent * 2) + (Keyword ?? string.Empty).PadRight(KeywordWidth) + Text;
        }
    }
}
