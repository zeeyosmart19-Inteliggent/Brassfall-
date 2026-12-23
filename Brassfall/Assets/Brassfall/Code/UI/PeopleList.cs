using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Core;
using Brassfall.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The people in this match, with mute, report and, for the host, remove.</summary>
    public static class PeopleList
    {
        public static void Fill(RectTransform list, Modes.Match match, Action<string> say)
        {
            var s = NetSession.Get; foreach (var f in match.All)
            {
                bool person = s.Client != null ? s.Client.Person[f.Id] : match.Human[f.Id]; if (!person || f == match.Me) continue; var who = f; string name = f.DisplayName; Kit.Step(list, name, () => L.T(s.Muted.Contains(name) ? "Muted" : "Heard"), _ => { if (!s.Muted.Remove(name)) s.Muted.Add(name); });
                Kit.Button(list, s.Host != null ? L.T("Remove") + "  " + name : L.T("Report") + "  " + name, 44f, () => { if (s.Host != null) s.Host.Kick(who.Id); else { s.Client.Report(who.Id); say(L.T("The host was told")); } });
            }
        }
    }
}
