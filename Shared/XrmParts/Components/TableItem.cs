using Formula81.XrmToolBox.Shared.Core.Components;
using Formula81.XrmToolBox.Shared.Xrm.Extensions.Metadata;
using Microsoft.Xrm.Sdk.Metadata;
using System;

namespace Formula81.XrmToolBox.Shared.XrmParts.Components
{
    /// <summary>
    /// A table in the table list (<see cref="Controls.TableListControl"/>)
    /// </summary>
    public class TableItem : ObservableObject, IIconifiable
    {
        public int? ObjectTypeCode { get; }
        public Guid? MetadataId { get; }
        public string LogicalName { get; }
        public string DisplayName { get; }
        public string SchemaName { get; }
        public string Description { get; }
        public bool IsCustom { get; }
        public bool IsManaged { get; }
        public bool IsActivity { get; }
        public bool IsValidForAdvancedFind { get; }
        public bool IsPrivate { get; }
        public bool IsIntersect { get; }
        public bool IsAuditEnabled { get; }
        public byte[] IconData { get; }

        /// <summary>Metadata has no flag for it, but Microsoft prefixes the display name of deprecated tables</summary>
        public bool IsDeprecated => DisplayName != null
            && (DisplayName.TrimStart().StartsWith("[Deprecated]", StringComparison.OrdinalIgnoreCase)
                || DisplayName.TrimStart().StartsWith("(Deprecated)", StringComparison.OrdinalIgnoreCase));

        private bool _isFavorite;
        public bool IsFavorite { get => _isFavorite; set => SetValue(nameof(IsFavorite), value, ref _isFavorite); }

        /// <summary>
        /// An invisible entry that keeps the Favorites group (and its header with the hidden count) in the list
        /// while every favorite is hidden. Groups of a collection view cannot be empty.
        /// </summary>
        public bool IsPlaceholder { get; private set; }

        public string ToolTip => string.IsNullOrEmpty(Description) ? $"{DisplayName}\n{LogicalName}" : $"{DisplayName}\n{LogicalName}\n\n{Description}";

        public TableItem(EntityMetadata entityMetadata, byte[] iconData, bool isFavorite)
        {
            ObjectTypeCode = entityMetadata.ObjectTypeCode;
            MetadataId = entityMetadata.MetadataId;
            LogicalName = entityMetadata.LogicalName;
            DisplayName = entityMetadata.GetDisplayLabel();
            SchemaName = entityMetadata.SchemaName;
            Description = entityMetadata.Description?.UserLocalizedLabel?.Label;
            IsCustom = entityMetadata.IsCustomEntity ?? false;
            IsManaged = entityMetadata.IsManaged ?? false;
            IsActivity = entityMetadata.IsActivity ?? false;
            IsValidForAdvancedFind = entityMetadata.IsValidForAdvancedFind ?? false;
            IsPrivate = entityMetadata.IsPrivate ?? false;
            IsIntersect = entityMetadata.IsIntersect ?? false;
            IsAuditEnabled = entityMetadata.IsAuditEnabled?.Value ?? false;
            IconData = iconData;
            _isFavorite = isFavorite;
        }

        private TableItem()
        {
            LogicalName = string.Empty;
            DisplayName = string.Empty;
            SchemaName = string.Empty;
        }

        internal static TableItem CreateFavoritesPlaceholder()
        {
            return new TableItem { _isFavorite = true, IsPlaceholder = true };
        }
    }
}
