using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FFUIOverhaul.Utils
{
    /// <summary>
    /// Tab and Shift+Tab move between the text fields of a window, such as the
    /// Minimum Quota and Maximum Quota fields in an item's window. The game's
    /// fields have no tab order of their own.
    ///
    /// It only acts while a text field is being typed in. From that field it
    /// climbs to the nearest parent that holds two or more usable fields, and
    /// treats those as the group, ordered top to bottom, then left to right.
    /// Leaving a field commits it the way clicking elsewhere does, and the next
    /// field opens with its whole value selected.
    /// </summary>
    internal static class TabFields
    {
        private const float RowTolerance = 6f;   // fields this close in height count as one row
        private static readonly List<Selectable> _group = new List<Selectable>();
        private static bool _loggedError;

        internal static void Tick()
        {
            if (FFUIOverhaulMod.EnableTabFields == null || !FFUIOverhaulMod.EnableTabFields.Value) return;
            if (!Input.GetKeyDown(KeyCode.Tab)) return;
            try
            {
                var es = EventSystem.current;
                var go = es != null ? es.currentSelectedGameObject : null;
                if (go == null) return;
                var current = FieldOn(go);
                if (current == null || !IsFocused(current)) return;

                CollectGroup(current);
                if (_group.Count < 2) return;
                int at = _group.IndexOf(current);
                if (at < 0) return;
                bool back = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                var next = _group[(at + (back ? _group.Count - 1 : 1)) % _group.Count];

                Leave(current);
                Enter(next);
            }
            catch (Exception e)
            {
                if (_loggedError) return;
                _loggedError = true;
                FFUIOverhaulMod.Log.Warning("[TabFields] " + e.Message);
            }
            finally { _group.Clear(); }
        }

        private static Selectable? FieldOn(GameObject go)
        {
            var tmp = go.GetComponent<TMP_InputField>();
            if (tmp != null) return tmp;
            return go.GetComponent<InputField>();
        }

        private static bool IsFocused(Selectable field) =>
            field is TMP_InputField tmp ? tmp.isFocused : field is InputField legacy && legacy.isFocused;

        private static bool Usable(Selectable field)
        {
            if (field == null || !field.isActiveAndEnabled || !field.IsInteractable()) return false;
            if (field is TMP_InputField tmp) return !tmp.readOnly;
            return field is InputField legacy && !legacy.readOnly;
        }

        /// <summary>The usable fields under the nearest parent that has more than one, in reading order.</summary>
        private static void CollectGroup(Selectable current)
        {
            _group.Clear();
            for (Transform t = current.transform.parent; t != null; t = t.parent)
            {
                _group.Clear();
                foreach (var f in t.GetComponentsInChildren<TMP_InputField>(false)) if (Usable(f)) _group.Add(f);
                foreach (var f in t.GetComponentsInChildren<InputField>(false)) if (Usable(f)) _group.Add(f);
                if (_group.Count >= 2) break;
            }
            _group.Sort((a, b) =>
            {
                Vector3 pa = a.transform.position, pb = b.transform.position;
                if (Mathf.Abs(pa.y - pb.y) > RowTolerance) return pb.y.CompareTo(pa.y);   // higher on screen first
                return pa.x.CompareTo(pb.x);
            });
        }

        private static void Leave(Selectable field)
        {
            // The field may have taken the Tab as a character before this ran.
            if (field is TMP_InputField tmp)
            {
                if (tmp.text.IndexOf('\t') >= 0) tmp.text = tmp.text.Replace("\t", "");
                tmp.DeactivateInputField();
            }
            else if (field is InputField legacy)
            {
                if (legacy.text.IndexOf('\t') >= 0) legacy.text = legacy.text.Replace("\t", "");
                legacy.DeactivateInputField();
            }
        }

        private static void Enter(Selectable field)
        {
            field.Select();
            if (field is TMP_InputField tmp)
            {
                tmp.ActivateInputField();
                tmp.selectionAnchorPosition = 0;
                tmp.selectionFocusPosition = tmp.text.Length;
            }
            else if (field is InputField legacy)
            {
                legacy.ActivateInputField();
                legacy.selectionAnchorPosition = 0;
                legacy.selectionFocusPosition = legacy.text.Length;
            }
        }
    }
}
