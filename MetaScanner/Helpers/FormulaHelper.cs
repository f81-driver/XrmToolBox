using Formula81.XrmToolBox.Tools.MetaScanner.Models;
using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Formula81.XrmToolBox.Tools.MetaScanner.Helpers
{
    /// <summary>
    /// Turns the FormulaDefinition of a calculated or rollup column (workflow XAML) into readable lines
    /// </summary>
    internal static class FormulaHelper
    {
        // Declared on the typed metadata classes (string, decimal, money, ...), not on AttributeMetadata
        internal const string FormulaDefinitionPropertyName = "FormulaDefinition";

        private const int CalculatedSourceType = 1;
        private const int RollupSourceType = 2;

        /// <returns>The formula of a calculated or rollup column, null for any other column</returns>
        internal static MetaFormula GetFormula(AttributeMetadata attributeMetadata)
        {
            if (attributeMetadata.SourceType != CalculatedSourceType && attributeMetadata.SourceType != RollupSourceType)
            {
                return null;
            }
            var definition = attributeMetadata.GetType().GetProperty(FormulaDefinitionPropertyName)?.GetValue(attributeMetadata) as string;
            if (string.IsNullOrWhiteSpace(definition))
            {
                return null;
            }
            var kind = MetadataHelper.GetSourceName(attributeMetadata.SourceType);
            List<MetaFormulaLine> lines;
            try
            {
                lines = new FormulaInterpreter(attributeMetadata.EntityLogicalName).Interpret(XDocument.Parse(definition));
            }
            catch (XmlException)
            {
                lines = new List<MetaFormulaLine>();
            }
            if (lines.Count == 0)
            {
                lines.Add(new MetaFormulaLine(0, null, "This formula could not be read. Right-click to copy the raw XML."));
            }
            return new MetaFormula(kind, definition, lines);
        }

        private class FormulaSection
        {
            public List<string> ConditionVariables { get; } = new List<string>();
            public string LastExpressionVariable { get; set; }
        }

        private class FormulaInterpreter
        {
            private const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
            private const string PrimaryEntityKey = "primaryEntity";
            private const string RelatedEntityKeyPrefix = "related_";

            private static readonly Regex QuotedRegex = new Regex("\"([^\"]*)\"", RegexOptions.Compiled);

            private readonly string _entityLogicalName;
            private readonly List<MetaFormulaLine> _lines = new List<MetaFormulaLine>();
            private readonly Dictionary<string, string> _expressions = new Dictionary<string, string>();
            private readonly Stack<FormulaSection> _sections = new Stack<FormulaSection>();

            public FormulaInterpreter(string entityLogicalName)
            {
                _entityLogicalName = entityLogicalName;
            }

            public List<MetaFormulaLine> Interpret(XDocument document)
            {
                var workflow = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Workflow");
                if (workflow != null)
                {
                    WalkChildren(workflow, 0);
                }
                return _lines;
            }

            private void WalkChildren(XElement element, int indent)
            {
                foreach (var child in element.Elements())
                {
                    Walk(child, indent);
                }
            }

            private void Walk(XElement element, int indent)
            {
                switch (element.Name.LocalName)
                {
                    case "ActivityReference":
                        WalkActivityReference(element, indent);
                        break;
                    case "Sequence":
                        WalkSequence(element, indent);
                        break;
                    case "GetEntityProperty":
                        SetExpression(element.Attribute("Value")?.Value,
                            FormatField(element.Attribute("Entity")?.Value, element.Attribute("Attribute")?.Value));
                        break;
                    case "SetEntityProperty":
                        _lines.Add(new MetaFormulaLine(indent, "SET",
                            $"{element.Attribute("Attribute")?.Value} = {Resolve(element.Attribute("Value")?.Value)}"));
                        break;
                    case "SetAttributeValue":
                        AddRelated(element, indent);
                        break;
                    case "Assign":
                    case "Variable":
                    case "Members":
                        break;
                    default:
                        if (!element.Name.LocalName.EndsWith(".Variables") && !element.Name.LocalName.EndsWith(".TargetType"))
                        {
                            WalkChildren(element, indent);
                        }
                        break;
                }
            }

            private void WalkSequence(XElement sequence, int indent)
            {
                var displayName = sequence.Attribute("DisplayName")?.Value;
                switch (displayName)
                {
                    case "Source":
                        _lines.Add(new MetaFormulaLine(indent, "SOURCE", _entityLogicalName));
                        var hierarchy = sequence.Descendants()
                            .FirstOrDefault(e => e.Name.LocalName == "Variable" && e.Attribute("Name")?.Value == "HierarchicalRelationshipName")
                            ?.Attribute("Default")?.Value;
                        var hierarchyName = Unwrap(hierarchy);
                        if (!string.IsNullOrEmpty(hierarchyName) && hierarchyName != "Nothing")
                        {
                            _lines.Add(new MetaFormulaLine(indent + 1, "HIERARCHY", Literal(hierarchyName)));
                        }
                        WalkSection(sequence, indent + 1, null);
                        break;
                    case "Target":
                        WalkSection(sequence, indent, null);
                        break;
                    case "Aggregate":
                        WalkSection(sequence, indent, "AGGREGATE");
                        break;
                    default:
                        WalkChildren(sequence, indent);
                        break;
                }
            }

            private void WalkSection(XElement sequence, int indent, string expressionKeyword)
            {
                var section = new FormulaSection();
                _sections.Push(section);
                try
                {
                    WalkChildren(sequence, indent);
                }
                finally
                {
                    _sections.Pop();
                }
                // Rollup filters are the conditions that no other condition combined
                var filterIndent = _lines.LastOrDefault()?.Keyword == "RELATED" ? indent + 1 : indent;
                foreach (var conditionVariable in section.ConditionVariables)
                {
                    _lines.Add(new MetaFormulaLine(filterIndent, "FILTER", Resolve(conditionVariable)));
                }
                if (expressionKeyword != null && section.LastExpressionVariable != null)
                {
                    _lines.Add(new MetaFormulaLine(indent, expressionKeyword, Resolve(section.LastExpressionVariable)));
                }
            }

            private void AddRelated(XElement setAttributeValue, int indent)
            {
                // In a rollup target: "<related table>.<lookup column>.<relationship>"
                if (_sections.Count == 0)
                {
                    return;
                }
                var parts = (setAttributeValue.Attribute("DisplayName")?.Value ?? string.Empty).Split('.');
                if (parts.Length == 3)
                {
                    _lines.Add(new MetaFormulaLine(indent, "RELATED", $"{parts[0]} by {parts[1]} ({parts[2]})"));
                }
                else if (!string.IsNullOrEmpty(setAttributeValue.Attribute("EntityName")?.Value))
                {
                    _lines.Add(new MetaFormulaLine(indent, "RELATED", setAttributeValue.Attribute("EntityName").Value));
                }
            }

            private void WalkActivityReference(XElement activityReference, int indent, bool isElse = false)
            {
                var activityName = GetActivityName(activityReference);
                switch (activityName)
                {
                    case "ConditionBranch":
                        WalkConditionBranch(activityReference, indent, isElse);
                        break;
                    case "EvaluateExpression":
                        EvaluateExpression(activityReference);
                        break;
                    case "EvaluateCondition":
                        EvaluateCondition(activityReference);
                        break;
                    case "EvaluateLogicalCondition":
                        EvaluateLogicalCondition(activityReference);
                        break;
                    default:
                        // ConditionSequence, Composite and the like: walk their activities
                        foreach (var activities in GetProperties(activityReference)
                            .Where(e => GetKey(e) == "Activities"))
                        {
                            WalkChildren(activities, indent);
                        }
                        break;
                }
            }

            private void WalkConditionBranch(XElement conditionBranch, int indent, bool isElse)
            {
                var conditionVariable = Unwrap(GetArgument(conditionBranch, "Condition"));
                ConsumeCondition(conditionVariable);
                var hasCondition = conditionVariable != null && _expressions.ContainsKey(conditionVariable);
                var properties = GetProperties(conditionBranch).ToList();
                var then = properties.FirstOrDefault(e => GetKey(e) == "Then");
                var @else = properties.FirstOrDefault(e => GetKey(e) == "Else");

                var thenIndent = indent;
                if (hasCondition)
                {
                    _lines.Add(new MetaFormulaLine(indent, isElse ? "ELSE IF" : "IF", Resolve(conditionVariable)));
                    thenIndent = indent + 1;
                }
                if (then != null)
                {
                    Walk(then, thenIndent);
                }
                if (@else == null || @else.Name.LocalName == "Null")
                {
                    return;
                }
                if (@else.Name.LocalName == "ActivityReference" && GetActivityName(@else) == "ConditionBranch")
                {
                    WalkActivityReference(@else, indent, true);
                }
                else
                {
                    _lines.Add(new MetaFormulaLine(indent, "ELSE", null));
                    Walk(@else, indent + 1);
                }
            }

            private void EvaluateExpression(XElement activityReference)
            {
                var expressionOperator = GetArgument(activityReference, "ExpressionOperator");
                var parameters = SplitParameters(GetArgument(activityReference, "Parameters"));
                var result = GetArgument(activityReference, "Result");
                SetExpression(result, FormatExpression(expressionOperator, parameters));
                if (_sections.Count > 0)
                {
                    _sections.Peek().LastExpressionVariable = Unwrap(result);
                }
            }

            private void EvaluateCondition(XElement activityReference)
            {
                var conditionOperator = GetArgument(activityReference, "ConditionOperator");
                var operand = Resolve(GetArgument(activityReference, "Operand"));
                var parameters = SplitParameters(GetArgument(activityReference, "Parameters")).Select(ResolveToken).ToList();
                var result = GetArgument(activityReference, "Result");
                SetExpression(result, FormatCondition(operand, conditionOperator, parameters));
                AddCondition(result);
            }

            private void EvaluateLogicalCondition(XElement activityReference)
            {
                var logicalOperator = (GetArgument(activityReference, "LogicalOperator") ?? "And").ToUpperInvariant();
                var left = Unwrap(GetArgument(activityReference, "LeftOperand"));
                var right = Unwrap(GetArgument(activityReference, "RightOperand"));
                ConsumeCondition(left);
                ConsumeCondition(right);
                var result = GetArgument(activityReference, "Result");
                SetExpression(result, $"{Group(Resolve(left), logicalOperator)} {logicalOperator} {Group(Resolve(right), logicalOperator)}");
                AddCondition(result);
            }

            private void AddCondition(string result)
            {
                var variable = Unwrap(result);
                if (variable != null && _sections.Count > 0)
                {
                    _sections.Peek().ConditionVariables.Add(variable);
                }
            }

            private void ConsumeCondition(string variable)
            {
                if (variable != null && _sections.Count > 0)
                {
                    _sections.Peek().ConditionVariables.Remove(variable);
                }
            }

            private void SetExpression(string variable, string expression)
            {
                var name = Unwrap(variable);
                if (!string.IsNullOrEmpty(name) && expression != null)
                {
                    _expressions[name] = expression;
                }
            }

            private string Resolve(string value)
            {
                return ResolveToken(Unwrap(value));
            }

            private string ResolveToken(string token)
            {
                return token != null && _expressions.TryGetValue(token, out var expression) ? expression : token;
            }

            private string FormatField(string entityExpression, string attribute)
            {
                // [InputEntities("related_<lookup>#<table>")] is a column of the table the lookup points to
                var key = QuotedRegex.Match(entityExpression ?? string.Empty).Groups[1].Value;
                if (key.StartsWith(RelatedEntityKeyPrefix, StringComparison.Ordinal))
                {
                    var lookup = key.Substring(RelatedEntityKeyPrefix.Length).Split('#')[0];
                    return $"{lookup}.{attribute}";
                }
                return attribute;
            }

            private string FormatExpression(string expressionOperator, IList<string> parameters)
            {
                switch (expressionOperator)
                {
                    case "CreateCrmType":
                        return FormatLiteral(parameters);
                    case "Add": return Join(parameters, " + ");
                    case "Subtract": return Join(parameters, " - ");
                    case "Multiply": return Join(parameters, " * ");
                    case "Divide": return Join(parameters, " / ");
                    case "RetrieveCurrentTime": return "NOW()";
                    default:
                        return $"{(expressionOperator ?? "?").ToUpperInvariant()}({string.Join(", ", parameters.Select(ResolveToken))})";
                }
            }

            private string Join(IEnumerable<string> parameters, string separator)
            {
                return string.Join(separator, parameters.Select(p => Group(ResolveToken(p), null)));
            }

            private static string FormatLiteral(IList<string> parameters)
            {
                // { WorkflowPropertyType.<type>, "value", ... }
                var type = parameters.FirstOrDefault()?.Split('.').Last();
                var values = parameters.Skip(1).Select(p => Literal(p)).ToList();
                switch (type)
                {
                    case "String":
                        return $"\"{values.FirstOrDefault()}\"";
                    case "OptionSetValue":
                    case "Boolean":
                    case "Integer":
                    case "Decimal":
                    case "Float":
                    case "Money":
                    case "DateTime":
                        return values.FirstOrDefault();
                    default:
                        return string.Join(", ", values);
                }
            }

            private static string FormatCondition(string operand, string conditionOperator, IList<string> parameters)
            {
                var values = string.Join(", ", parameters);
                switch (conditionOperator)
                {
                    case "Equal": return $"{operand} = {values}";
                    case "NotEqual": return $"{operand} <> {values}";
                    case "GreaterThan": return $"{operand} > {values}";
                    case "GreaterEqual": return $"{operand} >= {values}";
                    case "LessThan": return $"{operand} < {values}";
                    case "LessEqual": return $"{operand} <= {values}";
                    case "Null": return $"{operand} does not contain data";
                    case "NotNull": return $"{operand} contains data";
                    default:
                        var words = Regex.Replace(conditionOperator ?? "?", "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
                        return string.IsNullOrEmpty(values) ? $"{operand} {words}" : $"{operand} {words} {values}";
                }
            }

            private static string Group(string expression, string logicalOperator)
            {
                if (string.IsNullOrEmpty(expression) || expression.StartsWith("\""))
                {
                    return expression;
                }
                if (logicalOperator != null)
                {
                    // Only a mixed AND/OR needs parentheses
                    var other = logicalOperator == "AND" ? " OR " : " AND ";
                    return expression.Contains(other) ? $"({expression})" : expression;
                }
                return expression.Contains(" ") ? $"({expression})" : expression;
            }

            private static string Literal(string token)
            {
                return token != null && token.Length >= 2 && token.StartsWith("\"") && token.EndsWith("\"")
                    ? token.Substring(1, token.Length - 2)
                    : token;
            }

            /// <summary>"[name]" to "name"</summary>
            private static string Unwrap(string value)
            {
                var trimmed = value?.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    return null;
                }
                return trimmed.StartsWith("[") && trimmed.EndsWith("]") ? trimmed.Substring(1, trimmed.Length - 2).Trim() : trimmed;
            }

            /// <summary>Splits "[New Object() { a, "b, c", d }]" into a, "b, c" and d</summary>
            private static List<string> SplitParameters(string value)
            {
                var result = new List<string>();
                var text = Unwrap(value);
                if (text == null)
                {
                    return result;
                }
                var open = text.IndexOf('{');
                var close = text.LastIndexOf('}');
                if (open >= 0 && close > open)
                {
                    text = text.Substring(open + 1, close - open - 1);
                }
                var current = new StringBuilder();
                var inQuotes = false;
                foreach (var c in text)
                {
                    if (c == '"')
                    {
                        inQuotes = !inQuotes;
                    }
                    if (c == ',' && !inQuotes)
                    {
                        AddParameter(result, current);
                        continue;
                    }
                    current.Append(c);
                }
                AddParameter(result, current);
                return result;
            }

            private static void AddParameter(List<string> parameters, StringBuilder current)
            {
                var parameter = current.ToString().Trim();
                if (parameter.Length > 0)
                {
                    parameters.Add(parameter);
                }
                current.Clear();
            }

            private static string GetActivityName(XElement activityReference)
            {
                // "Microsoft.Crm.Workflow.Activities.ConditionBranch, Microsoft.Crm.Workflow, ..."
                var typeName = activityReference.Attribute("AssemblyQualifiedName")?.Value?.Split(',')[0];
                return typeName?.Split('.').Last();
            }

            private static string GetKey(XElement element)
            {
                return element.Attribute(XName.Get("Key", XamlNamespace))?.Value;
            }

            private static string GetArgument(XElement activityReference, string key)
            {
                var argument = activityReference.Elements()
                    .Where(e => e.Name.LocalName == "ActivityReference.Arguments")
                    .Elements()
                    .FirstOrDefault(e => GetKey(e) == key);
                return argument?.HasElements == false ? argument.Value : null;
            }

            private static IEnumerable<XElement> GetProperties(XElement activityReference)
            {
                return activityReference.Elements()
                    .Where(e => e.Name.LocalName == "ActivityReference.Properties")
                    .Elements();
            }
        }
    }
}
