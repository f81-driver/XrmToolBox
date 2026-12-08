using Formula81.XrmToolBox.Tools.MetaScanner.Helpers;
using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Formula81.XrmToolBox.Tools.MetaScanner.Models
{
    public class MetaAttribute
    {
        private readonly Lazy<IEnumerable<MetaProperty>> _properties;
        private readonly Lazy<MetaFormula> _formula;

        public AttributeMetadata Metadata { get; }

        public string LogicalName { get; }
        public string DisplayName { get; }
        public string SchemaName { get; }
        public string Description { get; }
        public string TypeName { get; }
        public string Details { get; }
        public string RequiredLevel { get; }
        public string Source { get; }
        public bool IsCustom { get; }
        public bool IsManaged { get; }
        public bool IsPrimaryId { get; }
        public bool IsPrimaryName { get; }
        public bool IsAuditEnabled { get; }
        public bool IsSearchable { get; }
        public bool IsSecured { get; }
        public bool IsHelper { get; }
        public int? MaxLength { get; }
        public IEnumerable<MetaOption> Options { get; }

        /// <summary>System or business required</summary>
        public bool IsRequired => Metadata.RequiredLevel?.Value == AttributeRequiredLevel.SystemRequired
            || Metadata.RequiredLevel?.Value == AttributeRequiredLevel.ApplicationRequired;
        public bool IsRecommended => Metadata.RequiredLevel?.Value == AttributeRequiredLevel.Recommended;
        /// <summary>Sorts the required columns first, then the recommended ones</summary>
        public int RequiredSortOrder => IsRequired ? 0 : IsRecommended ? 1 : 2;

        public bool HasOptions => Options != null;
        public int OptionCount => Options?.Count() ?? 0;

        /// <summary>Of the state and status columns: each state with its status reasons, shown instead of the flat list of choices</summary>
        public IReadOnlyList<MetaStateGroup> StateGroups { get; internal set; }
        public bool HasStateGroups => StateGroups != null;
        public IEnumerable<MetaProperty> Properties => _properties.Value;
        public MetaFormula Formula => _formula.Value;
        public bool HasFormula => Formula != null;

        public MetaAttribute(AttributeMetadata attributeMetadata)
        {
            Metadata = attributeMetadata;
            LogicalName = attributeMetadata.LogicalName;
            DisplayName = attributeMetadata.DisplayName?.UserLocalizedLabel?.Label ?? attributeMetadata.LogicalName;
            SchemaName = attributeMetadata.SchemaName;
            Description = attributeMetadata.Description?.UserLocalizedLabel?.Label;
            TypeName = MetadataHelper.GetTypeName(attributeMetadata);
            Details = MetadataHelper.GetDetails(attributeMetadata);
            RequiredLevel = MetadataHelper.GetRequiredLevelName(attributeMetadata.RequiredLevel?.Value);
            Source = MetadataHelper.GetSourceName(attributeMetadata.SourceType);
            IsCustom = attributeMetadata.IsCustomAttribute ?? false;
            IsManaged = attributeMetadata.IsManaged ?? false;
            IsPrimaryId = attributeMetadata.IsPrimaryId ?? false;
            IsPrimaryName = attributeMetadata.IsPrimaryName ?? false;
            IsAuditEnabled = attributeMetadata.IsAuditEnabled?.Value ?? false;
            IsSearchable = attributeMetadata.IsValidForAdvancedFind?.Value ?? false;
            IsSecured = attributeMetadata.IsSecured ?? false;
            // Name and yomi columns of lookups, choices and owners only mirror another column
            IsHelper = !string.IsNullOrEmpty(attributeMetadata.AttributeOf);
            MaxLength = MetadataHelper.GetMaxLength(attributeMetadata);
            Options = MetadataHelper.GetOptions(attributeMetadata);
            _formula = new Lazy<MetaFormula>(() => FormulaHelper.GetFormula(attributeMetadata));
            _properties = new Lazy<IEnumerable<MetaProperty>>(GetProperties);
        }

        private IEnumerable<MetaProperty> GetProperties()
        {
            // The formula definition is shown readable below the properties, so here its XML only takes one line; Copy Value copies all of it
            return PropertyHelper.GetProperties(Metadata)
                .Select(mp => mp.Name == FormulaHelper.FormulaDefinitionPropertyName && !string.IsNullOrEmpty(mp.Value)
                    ? new MetaProperty(mp.Name, Regex.Replace(mp.Value, @"\s+", " ").Trim(), rawValue: mp.Value)
                    : mp)
                .ToList();
        }
    }
}
