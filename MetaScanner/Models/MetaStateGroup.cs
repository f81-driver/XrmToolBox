using System.Collections.Generic;

namespace Formula81.XrmToolBox.Tools.MetaScanner.Models
{
    /// <summary>A state (statecode value) of a table with the status reasons (statuscode values) that belong to it</summary>
    public class MetaStateGroup
    {
        public MetaOption State { get; }
        public IReadOnlyList<MetaOption> Statuses { get; }

        public MetaStateGroup(MetaOption state, IReadOnlyList<MetaOption> statuses)
        {
            State = state;
            Statuses = statuses;
        }
    }
}
