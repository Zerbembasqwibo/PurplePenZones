// Zones and corridors for PurplePen (PurplePenZones fork).
// Difficulty levels ("svårighetsgrader") used for corridors and classes.

using System;
using System.Collections.Generic;

namespace PurplePen.Zones
{
    /// <summary>
    /// Course difficulty levels, ordered from easiest to hardest.
    /// The Swedish ladder has seven steps (Green, White, Yellow, Orange, Violet, Blue, Black);
    /// Red is kept as an extra level because it is used in some countries and some events.
    /// The numeric values are stored in files: never renumber them.
    /// </summary>
    public enum DifficultyLevel
    {
        Green = 1,
        White = 2,
        Yellow = 3,
        Orange = 4,
        Red = 5,
        Violet = 6,
        Blue = 7,
        Black = 8,
    }

    /// <summary>
    /// Display information for difficulty levels: colors used to draw corridors on screen
    /// and the slot each level takes in the shared diagonal hatch pattern.
    /// </summary>
    public static class DifficultyLevelInfo
    {
        /// <summary>Number of slots in the shared hatch pattern (one per level).</summary>
        public const int HatchSlotCount = 8;

        static readonly DifficultyLevel[] allLevels = {
            DifficultyLevel.Green, DifficultyLevel.White, DifficultyLevel.Yellow, DifficultyLevel.Orange,
            DifficultyLevel.Red, DifficultyLevel.Violet, DifficultyLevel.Blue, DifficultyLevel.Black
        };

        /// <summary>All levels, easiest first.</summary>
        public static IReadOnlyList<DifficultyLevel> AllLevels => allLevels;

        /// <summary>
        /// Slot of this level in the diagonal hatch pattern. Every level has its own fixed slot,
        /// so overlapping corridors draw their hatch lines side by side and all remain visible.
        /// </summary>
        public static int HatchSlot(DifficultyLevel level)
        {
            int index = Array.IndexOf(allLevels, level);
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(level));
            return index;
        }

        /// <summary>
        /// Strong color (ARGB) used for the dash-dot edge and hatch of a corridor.
        /// Violet is drawn blue-violet and black as dark gray, so that corridors are not confused
        /// with the purple course overprint or the black of the map.
        /// </summary>
        public static uint EdgeColor(DifficultyLevel level)
        {
            switch (level) {
                case DifficultyLevel.Green: return 0xFF2E8B3A;
                case DifficultyLevel.White: return 0xFF8C8C8C;
                case DifficultyLevel.Yellow: return 0xFFB89500;
                case DifficultyLevel.Orange: return 0xFFE07000;
                case DifficultyLevel.Red: return 0xFFC62828;
                case DifficultyLevel.Violet: return 0xFF5A4FC4;
                case DifficultyLevel.Blue: return 0xFF1E5BC6;
                case DifficultyLevel.Black: return 0xFF444444;
                default: throw new ArgumentOutOfRangeException(nameof(level));
            }
        }

        /// <summary>Light tint (ARGB) of the level, used for highlighting the selected corridor.</summary>
        public static uint LightColor(DifficultyLevel level)
        {
            switch (level) {
                case DifficultyLevel.Green: return 0xFFDFF2D8;
                case DifficultyLevel.White: return 0xFFF7F7F7;
                case DifficultyLevel.Yellow: return 0xFFFFF6C7;
                case DifficultyLevel.Orange: return 0xFFFFE3C7;
                case DifficultyLevel.Red: return 0xFFFBD9D9;
                case DifficultyLevel.Violet: return 0xFFE3E0F7;
                case DifficultyLevel.Blue: return 0xFFD9E6FB;
                case DifficultyLevel.Black: return 0xFFE2E2E2;
                default: throw new ArgumentOutOfRangeException(nameof(level));
            }
        }

        /// <summary>Text used in files. Stable: never change.</summary>
        public static string ToFileText(DifficultyLevel level)
        {
            switch (level) {
                case DifficultyLevel.Green: return "green";
                case DifficultyLevel.White: return "white";
                case DifficultyLevel.Yellow: return "yellow";
                case DifficultyLevel.Orange: return "orange";
                case DifficultyLevel.Red: return "red";
                case DifficultyLevel.Violet: return "violet";
                case DifficultyLevel.Blue: return "blue";
                case DifficultyLevel.Black: return "black";
                default: throw new ArgumentOutOfRangeException(nameof(level));
            }
        }

        /// <summary>Parses text from a file. Returns false for unknown text.</summary>
        public static bool TryParseFileText(string text, out DifficultyLevel level)
        {
            foreach (DifficultyLevel l in allLevels) {
                if (string.Equals(ToFileText(l), text, StringComparison.OrdinalIgnoreCase)) {
                    level = l;
                    return true;
                }
            }
            level = DifficultyLevel.White;
            return false;
        }
    }
}
