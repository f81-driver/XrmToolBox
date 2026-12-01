namespace Formula81.XrmToolBox.Shared.XrmParts.Components
{
    /// <summary>
    /// What a click on a table in the <see cref="Controls.TableListControl"/> does
    /// </summary>
    public enum TableListMode
    {
        /// <summary>Selects the table, which stays selected; <see cref="ITableListHost.TableSelected"/> is called</summary>
        Select,

        /// <summary>Runs an action for the table, as a button would; nothing stays selected and <see cref="ViewModels.TableListViewModel.TableInvoked"/> is raised</summary>
        Invoke
    }
}
