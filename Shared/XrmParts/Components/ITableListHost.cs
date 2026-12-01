using System;

namespace Formula81.XrmToolBox.Shared.XrmParts.Components
{
    /// <summary>
    /// What the table list needs from the tool hosting it: the stored settings and what selecting a table does
    /// </summary>
    public interface ITableListHost
    {
        /// <summary>The sort option, stored per connection</summary>
        string TableSortBy { get; set; }

        /// <summary>Comma separated keys of the checked table criteria, null for the defaults; stored per connection</summary>
        string TableCriteria { get; set; }

        bool IsFavoriteTable(string logicalName);

        /// <summary>Adds the table to the favorites, or removes it when it is one</summary>
        void FavorizeTable(string logicalName);

        void SaveTableListSettings();

        /// <summary>Asked before the user picks another table, for example to confirm discarding unsaved changes</summary>
        bool CanChangeTable();

        /// <param name="tableItem">The selected table, null when the list is cleared</param>
        /// <param name="attributeLogicalName">A column to select in the table, when there is one</param>
        void TableSelected(TableItem tableItem, string attributeLogicalName);

        void ShowTableListError(Exception exception, string title);
    }
}
