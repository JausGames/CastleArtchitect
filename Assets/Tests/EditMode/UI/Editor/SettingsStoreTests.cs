using System;
using System.Collections.Generic;
using System.IO;
using CastleArchitect.UI;
using CastleArchitect.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>A settings file held in memory, so no test touches the player's real file.</summary>
    internal sealed class MemorySettingsStorage : ISettingsStorage
    {
        public string Text;
        public int Writes;
        public bool FailReads;
        public bool FailWrites;

        public MemorySettingsStorage(string text = null) => Text = text;

        public string Location => "memory/settings.json";

        public string Read()
        {
            if (FailReads) throw new IOException("read refused by the test");
            return Text;
        }

        public void Write(string text)
        {
            if (FailWrites) throw new IOException("write refused by the test");
            Text = text;
            Writes++;
        }
    }

    /// <summary>Test fixtures for the settings stories: the real defaults file and settings files built from it.</summary>
    internal static class SettingsFixtures
    {
        public const string DefaultsPath = "Assets/Data/UI/Resources/SettingsDefaults.json";

        public static string DefaultsJson()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultsPath);
            Assert.IsNotNull(asset, DefaultsPath + " is missing");
            return asset.text;
        }

        public static SettingsDefaults Defaults() => SettingsDefaults.Parse(DefaultsJson());

        /// <summary>A complete, valid settings file with every value away from the defaults, then <paramref name="edit"/> applied.</summary>
        public static string File(SettingsDefaults d, Func<string, string> edit = null)
        {
            int scale = d.UiScaleChoices[d.UiScaleChoices.Count - 1];
            string json = "{\n" +
                "  \"format\": 1,\n" +
                "  \"ui_scale\": " + scale + ",\n" +
                "  \"ambient_occlusion\": \"soft\",\n" +
                "  \"orbit_speed\": " + d.CameraSpeedMax + ",\n" +
                "  \"zoom_speed\": " + d.CameraSpeedMin + ",\n" +
                "  \"reduce_motion\": " + (!d.ReduceMotion).ToString().ToLowerInvariant() + ",\n" +
                "  \"hints\": " + (!d.Hints).ToString().ToLowerInvariant() + ",\n" +
                "  \"seen_hints\": [\"build-first\", \"unit-runner\"]\n" +
                "}";
            return edit == null ? json : edit(json);
        }
    }

    /// <summary>Story 059 AC-1 to AC-5: the settings store, its file, its fallbacks and its change event.</summary>
    public class SettingsStoreTests
    {
        private SettingsDefaults _defaults;
        private List<string> _warnings;

        [SetUp]
        public void SetUp()
        {
            _defaults = SettingsFixtures.Defaults();
            _warnings = new List<string>();
        }

        private SettingsStore Store(ISettingsStorage storage) => new SettingsStore(_defaults, storage, _warnings.Add);

        private void AssertWarned(string fragment)
        {
            Assert.IsTrue(_warnings.Exists(w => w.Contains(fragment)),
                "expected a warning containing '" + fragment + "', got: " + string.Join(" | ", _warnings));
        }

        private void AssertAllDefaults(SettingsStore store)
        {
            Assert.AreEqual(_defaults.UiScale, store.UiScale, "ui_scale");
            Assert.AreEqual(_defaults.AmbientOcclusion, store.AmbientOcclusion, "ambient_occlusion");
            Assert.AreEqual(_defaults.OrbitSpeed, store.OrbitSpeed, "orbit_speed");
            Assert.AreEqual(_defaults.ZoomSpeed, store.ZoomSpeed, "zoom_speed");
            Assert.AreEqual(_defaults.ReduceMotion, store.ReduceMotion, "reduce_motion");
            Assert.AreEqual(_defaults.Hints, store.Hints, "hints");
        }

        // ---- AC-1 ----

        [Test]
        public void NoFile_EveryValueEqualsTheDefaultsFile()
        {
            SettingsStore store = Store(new MemorySettingsStorage());

            AssertAllDefaults(store);
            Assert.IsFalse(store.LoadedFromFile);
            Assert.IsEmpty(store.SeenHints);
            Assert.IsEmpty(_warnings, "a first launch is not a problem");
        }

        [Test]
        public void DefaultsFile_AmbientOcclusionIsFull_AndSpecValues()
        {
            Assert.AreEqual(AmbientOcclusionStrength.Full, _defaults.AmbientOcclusion, "owner 2026-12-23: AO defaults to Full");
            CollectionAssert.AreEqual(new[] { 100, 125, 150 }, _defaults.UiScaleChoices);
            Assert.AreEqual(100, _defaults.UiScale);
            Assert.AreEqual(50, _defaults.CameraSpeedMin);
            Assert.AreEqual(200, _defaults.CameraSpeedMax);
            Assert.AreEqual(100, _defaults.OrbitSpeed);
            Assert.AreEqual(100, _defaults.ZoomSpeed);
            Assert.IsFalse(_defaults.ReduceMotion);
            Assert.IsTrue(_defaults.Hints);
        }

        // ---- AC-2 ----

        [Test]
        public void SetValues_ThenRestart_ReadsBackTheSame_FromATempFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "CastleArchitectSettingsTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                SettingsStore first = Store(new FileSettingsStorage(folder));
                first.UiScale = 125;
                first.AmbientOcclusion = AmbientOcclusionStrength.Off;
                first.OrbitSpeed = _defaults.CameraSpeedMin;
                first.ZoomSpeed = _defaults.CameraSpeedMax;
                first.ReduceMotion = !_defaults.ReduceMotion;
                first.Hints = !_defaults.Hints;
                first.MarkHintSeen(SettingsStore.UnitHintId("brute"));

                SettingsStore second = Store(new FileSettingsStorage(folder));

                Assert.IsTrue(File.Exists(Path.Combine(folder, FileSettingsStorage.FileName)));
                Assert.IsTrue(second.LoadedFromFile);
                Assert.AreEqual(125, second.UiScale);
                Assert.AreEqual(AmbientOcclusionStrength.Off, second.AmbientOcclusion);
                Assert.AreEqual(_defaults.CameraSpeedMin, second.OrbitSpeed);
                Assert.AreEqual(_defaults.CameraSpeedMax, second.ZoomSpeed);
                Assert.AreEqual(!_defaults.ReduceMotion, second.ReduceMotion);
                Assert.AreEqual(!_defaults.Hints, second.Hints);
                Assert.IsTrue(second.IsHintSeen("unit-brute"));
                Assert.IsEmpty(_warnings);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void EachChange_WritesTheFile()
        {
            var storage = new MemorySettingsStorage();
            SettingsStore store = Store(storage);

            store.UiScale = 150;
            store.MarkHintSeen("build-first");

            Assert.AreEqual(2, storage.Writes);
            StringAssert.Contains("\"ui_scale\": 150", storage.Text);
            StringAssert.Contains("build-first", storage.Text);
        }

        // ---- AC-3 ----

        [Test]
        public void BrokenFile_FallsBackToDefaults_AndLogsWhy()
        {
            SettingsStore store = Store(new MemorySettingsStorage("{ \"ui_scale\": 125, oops"));

            AssertAllDefaults(store);
            AssertWarned("not valid JSON");
        }

        [Test]
        public void EmptyFile_FallsBackToDefaults_AndLogsWhy()
        {
            AssertAllDefaults(Store(new MemorySettingsStorage("   ")));
            AssertWarned("empty");
        }

        [Test]
        public void UnreadableFile_FallsBackToDefaults_AndLogsWhy()
        {
            AssertAllDefaults(Store(new MemorySettingsStorage("{}") { FailReads = true }));
            AssertWarned("could not be read");
        }

        [Test]
        public void MissingKey_TakesTheDefault_KeepsTheRest_AndLogsTheKey()
        {
            string file = SettingsFixtures.File(_defaults, j => j.Replace("\"orbit_speed\"", "\"orbit_speed_removed\""));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(_defaults.OrbitSpeed, store.OrbitSpeed);
            Assert.AreEqual(_defaults.CameraSpeedMin, store.ZoomSpeed, "the other keys still load");
            Assert.AreEqual(AmbientOcclusionStrength.Soft, store.AmbientOcclusion);
            AssertWarned("no 'orbit_speed'");
        }

        [Test]
        public void MissingBoolKey_TakesTheDefault_NotFalse()
        {
            string file = SettingsFixtures.File(_defaults, j => j.Replace("\"hints\"", "\"hints_removed\""));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(_defaults.Hints, store.Hints);
            AssertWarned("no 'hints'");
        }

        [Test]
        public void UnknownKey_IsIgnored_AndLogged()
        {
            string file = SettingsFixtures.File(_defaults, j => j.Replace("\"format\": 1,", "\"format\": 1,\n  \"colourblind\": true,"));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(AmbientOcclusionStrength.Soft, store.AmbientOcclusion, "known keys still load");
            AssertWarned("unknown key 'colourblind'");
            Assert.AreEqual(1, _warnings.Count, string.Join(" | ", _warnings));
        }

        [Test]
        public void UiScaleNotAChoice_TakesTheDefault_AndLogsWhy()
        {
            string file = SettingsFixtures.File(_defaults, j => j.Replace("\"ui_scale\": 150", "\"ui_scale\": 130"));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(_defaults.UiScale, store.UiScale);
            AssertWarned("'ui_scale' 130");
        }

        [Test]
        public void SpeedOutOfRange_TakesTheDefault_AndLogsWhy()
        {
            string file = SettingsFixtures.File(_defaults, j => j
                .Replace("\"orbit_speed\": " + _defaults.CameraSpeedMax, "\"orbit_speed\": " + (_defaults.CameraSpeedMax + 1))
                .Replace("\"zoom_speed\": " + _defaults.CameraSpeedMin, "\"zoom_speed\": " + (_defaults.CameraSpeedMin - 1)));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(_defaults.OrbitSpeed, store.OrbitSpeed);
            Assert.AreEqual(_defaults.ZoomSpeed, store.ZoomSpeed);
            AssertWarned("'orbit_speed'");
            AssertWarned("'zoom_speed'");
        }

        [Test]
        public void UnknownAmbientOcclusionWord_TakesTheDefault_AndLogsWhy()
        {
            string file = SettingsFixtures.File(_defaults, j => j.Replace("\"soft\"", "\"ultra\""));
            SettingsStore store = Store(new MemorySettingsStorage(file));

            Assert.AreEqual(_defaults.AmbientOcclusion, store.AmbientOcclusion);
            AssertWarned("'ambient_occlusion' 'ultra'");
        }

        [Test]
        public void FailedWrite_IsLogged_AndTheChangeStillHolds()
        {
            SettingsStore store = Store(new MemorySettingsStorage { FailWrites = true });

            store.UiScale = 125;

            Assert.AreEqual(125, store.UiScale);
            AssertWarned("could not be written");
        }

        [Test]
        public void SetOutsideTheAllowedValues_Throws()
        {
            SettingsStore store = Store(new MemorySettingsStorage());

            Assert.Throws<ArgumentOutOfRangeException>(() => store.UiScale = 110);
            Assert.Throws<ArgumentOutOfRangeException>(() => store.OrbitSpeed = _defaults.CameraSpeedMax + 1);
            Assert.Throws<ArgumentOutOfRangeException>(() => store.ZoomSpeed = _defaults.CameraSpeedMin - 1);
        }

        // ---- AC-4 ----

        [Test]
        public void RestoreDefaults_ReturnsEveryValue_AndKeepsSeenHints()
        {
            var storage = new MemorySettingsStorage(SettingsFixtures.File(_defaults));
            SettingsStore store = Store(storage);

            store.RestoreDefaults();

            AssertAllDefaults(store);
            Assert.IsTrue(store.IsHintSeen("build-first"));
            Assert.IsTrue(store.IsHintSeen("unit-runner"));
            AssertAllDefaults(Store(new MemorySettingsStorage(storage.Text)));
        }

        [Test]
        public void ShowHintsAgain_ClearsEverySeenHint_UnitHintsIncluded()
        {
            var storage = new MemorySettingsStorage(SettingsFixtures.File(_defaults));
            SettingsStore store = Store(storage);

            store.ShowHintsAgain();

            Assert.IsEmpty(store.SeenHints);
            Assert.IsFalse(Store(new MemorySettingsStorage(storage.Text)).IsHintSeen("unit-runner"));
        }

        [Test]
        public void UnitHintId_IsUnitDashId()
        {
            Assert.AreEqual("unit-archer", SettingsStore.UnitHintId("archer"));
        }

        // ---- AC-5 (the store's half; SettingsApplyTests holds the apply half) ----

        [Test]
        public void EachSetting_RaisesSettingsChangedOnce_WithItsKey()
        {
            SettingsStore store = Store(new MemorySettingsStorage());
            var raised = new List<SettingKey>();
            store.SettingsChanged += raised.Add;

            store.UiScale = 125;
            store.AmbientOcclusion = AmbientOcclusionStrength.Soft;
            store.OrbitSpeed = _defaults.CameraSpeedMax;
            store.ZoomSpeed = _defaults.CameraSpeedMin;
            store.ReduceMotion = !store.ReduceMotion;
            store.Hints = !store.Hints;
            store.MarkHintSeen("build-first");
            store.ShowHintsAgain();

            CollectionAssert.AreEqual(new[]
            {
                SettingKey.UiScale, SettingKey.AmbientOcclusion, SettingKey.OrbitSpeed, SettingKey.ZoomSpeed,
                SettingKey.ReduceMotion, SettingKey.Hints, SettingKey.SeenHints, SettingKey.SeenHints
            }, raised);
        }

        [Test]
        public void SettingTheSameValue_RaisesNothing_AndWritesNothing()
        {
            var storage = new MemorySettingsStorage();
            SettingsStore store = Store(storage);
            int raised = 0;
            store.SettingsChanged += _ => raised++;

            store.UiScale = store.UiScale;
            store.AmbientOcclusion = store.AmbientOcclusion;
            store.ReduceMotion = store.ReduceMotion;
            store.ShowHintsAgain();
            store.RestoreDefaults();

            Assert.AreEqual(0, raised);
            Assert.AreEqual(0, storage.Writes);
        }

        [Test]
        public void RestoreDefaults_RaisesOncePerChangedKey_AfterOneWrite()
        {
            var storage = new MemorySettingsStorage(SettingsFixtures.File(_defaults));
            SettingsStore store = Store(storage);
            var raised = new List<SettingKey>();
            store.SettingsChanged += key =>
            {
                raised.Add(key);
                Assert.AreEqual(1, storage.Writes, "the file is written before listeners run");
            };

            store.RestoreDefaults();

            CollectionAssert.AreEquivalent(new[]
            {
                SettingKey.UiScale, SettingKey.AmbientOcclusion, SettingKey.OrbitSpeed, SettingKey.ZoomSpeed,
                SettingKey.ReduceMotion, SettingKey.Hints
            }, raised);
        }

        // ---- AC-6 (the store's half) ----

        [Test]
        public void ConstrainedQuality_ReportsAmbientOcclusionLockedOff()
        {
            SettingsStore store = Store(new MemorySettingsStorage());
            store.AmbientOcclusion = AmbientOcclusionStrength.Soft;

            Assert.AreEqual(AmbientOcclusionStrength.Off, store.AmbientOcclusionFor(LightingQuality.Constrained, out bool locked));
            Assert.IsTrue(locked);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, store.AmbientOcclusionFor(LightingQuality.Full, out locked));
            Assert.IsFalse(locked);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, store.AmbientOcclusionFor(LightingQuality.PerState, out locked));
            Assert.IsFalse(locked);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, store.AmbientOcclusion, "the lock does not change the choice");
        }
    }
}
