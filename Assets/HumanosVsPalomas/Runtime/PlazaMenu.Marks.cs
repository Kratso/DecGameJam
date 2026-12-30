using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    // Placeholder markers until #55. A filled arrow follows a target somebody can see.
    // An empty square with a countdown stays where it was last seen.
    internal sealed partial class PlazaMenu
    {
        readonly List<PublicMark> marks = new();
        readonly Dictionary<byte, Vector3> followed = new();

        void Marks(float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            session.Street.Marks(marks);
            if (marks.Count == 0) followed.Clear();
            var lens = Camera.main;
            if (!lens) return;
            foreach (var mark in marks)
            {
                var point = mark.Point;
                // The host's steps arrive 30 times a second. Never smooth a spot that must stand still.
                if (mark.Live && followed.TryGetValue(mark.Slot, out var from) && (point - from).sqrMagnitude < 1)
                    point = Vector3.Lerp(from, point, 1 - Mathf.Exp(-20 * Time.deltaTime));
                followed[mark.Slot] = point;
                var at = lens.WorldToScreenPoint(point + Vector3.up * (mark.Live ? 2.1f : 1));
                if (at.z <= 0) continue;
                float x = at.x / scale, y = (Screen.height - at.y) / scale;
                if (mark.Live)
                {
                    for (int row = 0; row < 7; ++row)
                    {
                        float half = 14 - row * 2;
                        Fill(x - half - 2, y - 21 + row * 3, half * 2 + 4, 4, Ink);
                    }
                    for (int row = 0; row < 7; ++row)
                    {
                        float half = 13 - row * 2;
                        Fill(x - half, y - 20 + row * 3, half * 2, 3, Gold);
                    }
                    continue;
                }
                Frame(x, y, 17, 7, Ink);
                Frame(x, y, 16, 4, Cream);
                Fill(x - 20, y + 20, 40, 22, Shade);
                Text(x - 20, y + 20, 40, 22, $"{mark.Left / (float)MatchRound.Hz:0.0}", 14, Cream, true,
                    TextAnchor.MiddleCenter);
            }
        }

        static void Frame(float x, float y, float half, float line, Color tint)
        {
            Fill(x - half, y - half, half * 2, line, tint);
            Fill(x - half, y + half - line, half * 2, line, tint);
            Fill(x - half, y - half, line, half * 2, tint);
            Fill(x + half - line, y - half, line, half * 2, tint);
        }
    }
}
