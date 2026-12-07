# Release History

## 1.0.0 (Unreleased)

Initial release of Meta Scanner, a friendlier way to browse Dataverse metadata.

### Features Added

- Table list with icons, filtering as you type (applied once you stop typing, so fast typing does not lag) on display, logical and schema name or type code, table criteria to combine (custom, system, activity, valid for Advanced Find, public, audit enabled, intersect, deprecated) with a count of the tables they hide, sorting on display or logical name, and favorites, criteria and the last selected table per connection. The same table list as View Driver; Meta Scanner shows all tables by default
- Table overview card with the key facts (type code, logical, schema and entity set name, primary columns, ownership) and color coded badges for custom/system, managed/unmanaged and audit
- Columns tab with a round badge in front of each column for its required level (red ! for required, blue + for recommended), friendly type names, details (max length, lookup targets, choice count, precision), sortable grid, type filter and helper columns hidden by default
- Column details pane with the column's name, type and description, every column property, and below them its choice values in an expandable section. For the state and status columns that section lists each state with its status reasons below it, the default status reason of a state marked as default
- Calculated and rollup columns show their formula readable (conditions, actions, related table, filters and aggregate) in an expandable section below the properties, instead of the raw XAML, with Copy Formula and Copy Raw XML in the context menu
- Relationships (one-to-many, many-to-one, many-to-many), alternate keys, privileges and all table properties, each with its own filter
- Scan: search every table, column and choice value of the environment at once, and jump straight to the result
- Copy names from any row, and the value or display name of a choice (choice, multi choice, state and status columns) from its context menu; open a table in the maker portal or its records in the browser
- Export columns and scan results to CSV
