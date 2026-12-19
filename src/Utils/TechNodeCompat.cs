using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FFUIOverhaul.Utils
{
    /// <summary>
    /// TechTreeManager.GetTechTreeNodeData gained a ninth out parameter (kpuCost) in FF 1.2.
    /// Calling it directly binds to one signature at compile time, so this finds whichever
    /// one the running game has and fills the fields KC uses.
    /// </summary>
    internal static class TechNodeCompat
    {
        private static MethodInfo? _method;
        private static bool _looked;

        internal static bool Get(TechTreeManager tm, int id, out TechTreeNodeData.State state,
            out int numRanks, out int curRank, out int[]? prereqIds)
            => Get(tm, id, out state, out numRanks, out curRank, out prereqIds, out _);

        /// <summary>As above, plus the knowledge point cost of one rank: the node's own cost in
        /// FF 1.2, where techs cost different amounts, and 1 on older versions.</summary>
        internal static bool Get(TechTreeManager tm, int id, out TechTreeNodeData.State state,
            out int numRanks, out int curRank, out int[]? prereqIds, out int cost)
        {
            state = TechTreeNodeData.State.Unknown; numRanks = 1; curRank = 0; prereqIds = null; cost = 1;
            if (tm == null) return false;
            if (!_looked)
            {
                _looked = true;
                foreach (var m in typeof(TechTreeManager).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (m.Name == "GetTechTreeNodeData" && m.GetParameters().Length >= 8
                        && m.GetParameters()[0].ParameterType == typeof(int)) { _method = m; break; }
                if (_method == null) FFUIOverhaulMod.Log.Warning("[TechNodeCompat] GetTechTreeNodeData not found");
            }
            if (_method == null) return false;
            var args = new object?[_method.GetParameters().Length];
            args[0] = id;
            if (!(bool)_method.Invoke(tm, args)) return false;
            state = (TechTreeNodeData.State)args[3]!;
            numRanks = (int)args[4]!;
            curRank = (int)args[5]!;
            prereqIds = args[6] as int[];
            if (args.Length >= 9 && args[8] is int c && c > 0) cost = c;
            return true;
        }
    }
}
