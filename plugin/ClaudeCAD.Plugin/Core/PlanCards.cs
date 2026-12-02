using System;
using System.Collections.Generic;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// The plan cards of the chat (nâng cấp đợt I3, KTI-19 / nghi vấn 3 / KTI-36): which card ids carry a parameter table (its
    /// "Làm theo kế hoạch" approves the numbers) and which card is the newest (only its buttons count). The assistant's ids may
    /// start again (a restarted assistant, a new chat, another drawing): <see cref="Forget"/> then, so no old card keeps its mark.
    /// </summary>
    public sealed class PlanCards
    {
        private readonly object _gate = new object();
        private readonly HashSet<string> _withTable = new HashSet<string>(StringComparer.Ordinal);
        private string _latest;

        /// <summary>A card is shown: it is the newest; it has a table or not (a card without one drops an older card's mark of the same id).</summary>
        public void Shown(string id, bool hasTable)
        {
            lock (_gate)
            {
                if (hasTable) _withTable.Add(id ?? "");
                else _withTable.Remove(id ?? "");
                _latest = id;
            }
        }

        /// <summary>A newer card replaced this one.</summary>
        public bool Stale(string id) { lock (_gate) return _latest != null && id != _latest; }

        public bool HasTable(string id) { lock (_gate) return _withTable.Contains(id ?? ""); }

        /// <summary>KTJ-06: the newest card (null: none).</summary>
        public string Latest { get { lock (_gate) return _latest; } }

        public void Forget() { lock (_gate) { _withTable.Clear(); _latest = null; } }
    }
}
