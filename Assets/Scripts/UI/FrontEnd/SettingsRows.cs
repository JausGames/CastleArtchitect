using System;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>The focusable items of the Settings screen, in focus order (top to bottom).</summary>
    public enum SettingsRow
    {
        /// <summary>Display: UI scale, a stepper over the defaults' choices.</summary>
        UiScale,
        /// <summary>Display: ambient occlusion, a stepper Off &lt; Soft &lt; Full; locked under Constrained quality.</summary>
        AmbientOcclusion,
        /// <summary>Camera: orbit speed, a stepper with a fill track.</summary>
        OrbitSpeed,
        /// <summary>Camera: zoom speed, a stepper with a fill track.</summary>
        ZoomSpeed,
        /// <summary>Comfort: reduce motion, a toggle.</summary>
        ReduceMotion,
        /// <summary>Comfort: first-run hints, a toggle.</summary>
        Hints,
        /// <summary>Comfort: "Show again" clears the seen-hint flags and turns hints on.</summary>
        ShowAgain,
        /// <summary>"Restore defaults".</summary>
        RestoreDefaults,
        /// <summary>"Back" (Esc): closes the screen.</summary>
        Back
    }

    /// <summary>
    /// What each Settings row shows and does to the <see cref="SettingsStore"/> (story 062): the stepper range, position
    /// and text of each stepper row, the state of each toggle, and the buttons' actions. Plain C#, so the row-to-store
    /// mapping is tested without IMGUI; <see cref="SettingsScreen"/> draws it. Writing the store is what applies a change:
    /// story 059's <see cref="SettingsApplier"/> listens to it.
    /// </summary>
    public sealed class SettingsRows
    {
        /// <summary>One step of the orbit and zoom speed steppers, in percent (Shift: five steps).</summary>
        public const int SpeedStep = 10;

        /// <summary>Every row, in focus order.</summary>
        public static readonly SettingsRow[] Order = (SettingsRow[])Enum.GetValues(typeof(SettingsRow));

        // Stepper order: Left lowers, so Full is the top of the range ("Lower is flatter and faster").
        private static readonly AmbientOcclusionStrength[] AmbientOcclusionOrder =
        {
            AmbientOcclusionStrength.Off, AmbientOcclusionStrength.Soft, AmbientOcclusionStrength.Full
        };

        /// <summary>Show the rows of <paramref name="store"/>.</summary>
        public SettingsRows(SettingsStore store)
        {
            Store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>The settings the rows read and write.</summary>
        public SettingsStore Store { get; }

        /// <summary>
        /// Whether ambient occlusion is set by the lighting quality (Constrained): the row then reads
        /// <see cref="SettingsStrings.AmbientOcclusionLocked"/>, is skipped by the focus ring and cannot change.
        /// </summary>
        public bool AmbientOcclusionLocked { get; set; }

        /// <summary>Whether "Show again" would do anything: a hint has been seen, or hints are off.</summary>
        public bool CanShowAgain => Store.SeenHints.Count > 0 || !Store.Hints;

        /// <summary>The kind of control a row is, for the focus list.</summary>
        public static FocusKind Kind(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.UiScale:
                case SettingsRow.AmbientOcclusion:
                case SettingsRow.OrbitSpeed:
                case SettingsRow.ZoomSpeed:
                    return FocusKind.Stepper;
                case SettingsRow.ReduceMotion:
                case SettingsRow.Hints:
                    return FocusKind.Toggle;
                default:
                    return FocusKind.Button;
            }
        }

        /// <summary>The row's label, or null for the buttons (their label is their text).</summary>
        public static string Label(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.UiScale: return SettingsStrings.UiScale;
                case SettingsRow.AmbientOcclusion: return SettingsStrings.AmbientOcclusion;
                case SettingsRow.OrbitSpeed: return SettingsStrings.OrbitSpeed;
                case SettingsRow.ZoomSpeed: return SettingsStrings.ZoomSpeed;
                case SettingsRow.ReduceMotion: return SettingsStrings.ReduceMotion;
                case SettingsRow.Hints: return SettingsStrings.Hints;
                case SettingsRow.ShowAgain: return SettingsStrings.ShowAgain;
                case SettingsRow.RestoreDefaults: return SettingsStrings.RestoreDefaults;
                default: return SettingsStrings.Back;
            }
        }

        /// <summary>Whether the row can take focus and change now.</summary>
        public bool IsEnabled(SettingsRow row) =>
            row == SettingsRow.AmbientOcclusion ? !AmbientOcclusionLocked :
            row == SettingsRow.ShowAgain ? CanShowAgain : true;

        /// <summary>The stepper range of a stepper row: UI scale and ambient occlusion step through choice indices.</summary>
        public StepperRange Range(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.UiScale: return new StepperRange(0f, Store.Defaults.UiScaleChoices.Count - 1, 1f);
                case SettingsRow.AmbientOcclusion: return new StepperRange(0f, AmbientOcclusionOrder.Length - 1, 1f);
                case SettingsRow.OrbitSpeed:
                case SettingsRow.ZoomSpeed:
                    return new StepperRange(Store.Defaults.CameraSpeedMin, Store.Defaults.CameraSpeedMax, SpeedStep);
                default: throw new ArgumentException(row + " is not a stepper row.", nameof(row));
            }
        }

        /// <summary>The stepper position of a stepper row, read from the store.</summary>
        public float Value(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.UiScale:
                    for (int i = 0; i < Store.Defaults.UiScaleChoices.Count; i++)
                        if (Store.Defaults.UiScaleChoices[i] == Store.UiScale) return i;
                    return 0f;
                case SettingsRow.AmbientOcclusion: return Array.IndexOf(AmbientOcclusionOrder, Store.AmbientOcclusion);
                case SettingsRow.OrbitSpeed: return Store.OrbitSpeed;
                case SettingsRow.ZoomSpeed: return Store.ZoomSpeed;
                default: throw new ArgumentException(row + " is not a stepper row.", nameof(row));
            }
        }

        /// <summary>The value text of a stepper row ("125 %", "Soft", "Off (set by quality)").</summary>
        public string Text(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.UiScale: return SettingsStrings.Percent(Store.UiScale);
                case SettingsRow.AmbientOcclusion:
                    if (AmbientOcclusionLocked) return SettingsStrings.AmbientOcclusionLocked;
                    return Word(Store.AmbientOcclusion);
                case SettingsRow.OrbitSpeed: return SettingsStrings.Percent(Store.OrbitSpeed);
                case SettingsRow.ZoomSpeed: return SettingsStrings.Percent(Store.ZoomSpeed);
                default: throw new ArgumentException(row + " is not a stepper row.", nameof(row));
            }
        }

        /// <summary>
        /// Set a stepper row to stepper position <paramref name="value"/> (snapped and held inside its range) and write
        /// it to the store. The ambient occlusion row changes nothing while locked.
        /// </summary>
        public void Set(SettingsRow row, float value)
        {
            if (!IsEnabled(row)) return;
            int at = Mathf.RoundToInt(ClayUi.SnapValue(value, Range(row)));
            switch (row)
            {
                case SettingsRow.UiScale: Store.UiScale = Store.Defaults.UiScaleChoices[at]; break;
                case SettingsRow.AmbientOcclusion: Store.AmbientOcclusion = AmbientOcclusionOrder[at]; break;
                case SettingsRow.OrbitSpeed: Store.OrbitSpeed = at; break;
                case SettingsRow.ZoomSpeed: Store.ZoomSpeed = at; break;
                default: throw new ArgumentException(row + " is not a stepper row.", nameof(row));
            }
        }

        /// <summary>Move a stepper row by signed <paramref name="steps"/>, as Left/Right (±1) or Shift (±5) would.</summary>
        public void Step(SettingsRow row, int steps) => Set(row, ClayUi.StepValue(Value(row), steps, Range(row)));

        /// <summary>The state of a toggle row.</summary>
        public bool IsOn(SettingsRow row)
        {
            switch (row)
            {
                case SettingsRow.ReduceMotion: return Store.ReduceMotion;
                case SettingsRow.Hints: return Store.Hints;
                default: throw new ArgumentException(row + " is not a toggle row.", nameof(row));
            }
        }

        /// <summary>Set a toggle row and write it to the store.</summary>
        public void SetOn(SettingsRow row, bool on)
        {
            switch (row)
            {
                case SettingsRow.ReduceMotion: Store.ReduceMotion = on; break;
                case SettingsRow.Hints: Store.Hints = on; break;
                default: throw new ArgumentException(row + " is not a toggle row.", nameof(row));
            }
        }

        /// <summary>"Show again": clear every seen-hint flag and turn first-run hints on (owner, 2026-12-24).</summary>
        public void ShowAgain()
        {
            Store.ShowHintsAgain();
            Store.Hints = true;
        }

        /// <summary>"Restore defaults": every value back to the defaults file; the seen-hint flags stay.</summary>
        public void RestoreDefaults() => Store.RestoreDefaults();

        /// <summary>The word for an ambient occlusion strength.</summary>
        public static string Word(AmbientOcclusionStrength strength) =>
            strength == AmbientOcclusionStrength.Full ? SettingsStrings.Full :
            strength == AmbientOcclusionStrength.Soft ? SettingsStrings.Soft : SettingsStrings.Off;
    }
}
