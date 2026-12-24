using System.Collections.Generic;
using CastleArchitect.UI;
using CastleArchitect.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 059 AC-5 to AC-7: each change reaches <see cref="ClayUi"/>, <see cref="OrbitCamera"/> and
    /// <see cref="StateLightingController"/> in the same call; launch overrides win and are never saved; camera speed
    /// multipliers; the Soft SSAO strength in the lighting data.
    /// </summary>
    public class SettingsApplyTests
    {
        private float _savedScale;
        private bool _savedReduceMotion;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private SettingsDefaults _defaults;
        private List<string> _log;

        [SetUp]
        public void SetUp()
        {
            _savedScale = ClayUi.UserScale;
            _savedReduceMotion = ClayUi.ReduceMotion;
            _defaults = SettingsFixtures.Defaults();
            _log = new List<string>();
        }

        [TearDown]
        public void TearDown()
        {
            ClayUi.UserScale = _savedScale;
            ClayUi.ReduceMotion = _savedReduceMotion;
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        private SettingsStore Store(MemorySettingsStorage storage = null) =>
            new SettingsStore(_defaults, storage ?? new MemorySettingsStorage(), null);

        private T Make<T>() where T : Component
        {
            var go = new GameObject(typeof(T).Name + " (test)");
            _objects.Add(go);
            return go.AddComponent<T>();
        }

        // ---- AC-5: the listener applies each change the same call, one log line each ----

        [Test]
        public void UiScaleChange_SetsClayUiUserScale()
        {
            SettingsStore store = Store();
            using (var applier = new SettingsApplier(store, null, _log.Add))
            {
                applier.ApplyUi();
                store.UiScale = 150;

                Assert.AreEqual(1.5f, ClayUi.UserScale, 1e-6f);
                Assert.IsTrue(_log.Exists(l => l.Contains("UI scale 150 %")), string.Join(" | ", _log));
            }
        }

        [Test]
        public void ReduceMotionChange_SetsClayUiReduceMotion()
        {
            SettingsStore store = Store();
            using (new SettingsApplier(store, null, _log.Add))
            {
                store.ReduceMotion = true;
                Assert.IsTrue(ClayUi.ReduceMotion);

                store.ReduceMotion = false;
                Assert.IsFalse(ClayUi.ReduceMotion);
                Assert.AreEqual(2, _log.FindAll(l => l.Contains("reduce motion")).Count);
            }
        }

        [Test]
        public void CameraSpeedChange_ReachesTheOrbitCamera()
        {
            var orbit = Make<OrbitCamera>();
            float orbitBase = orbit.OrbitSensitivity;
            float zoomBase = orbit.ZoomSensitivity;
            SettingsStore store = Store();
            using (new SettingsApplier(store, null, _log.Add))
            {
                store.OrbitSpeed = 150;
                store.ZoomSpeed = 50;

                Assert.AreEqual(orbitBase * 1.5f, orbit.OrbitSensitivity, 1e-6f);
                Assert.AreEqual(zoomBase * 0.5f, orbit.ZoomSensitivity, 1e-6f);
                Assert.IsTrue(_log.Exists(l => l.Contains("orbit speed 150 %")), string.Join(" | ", _log));
            }
        }

        [Test]
        public void AmbientOcclusionChange_ReachesTheLightingController()
        {
            var lighting = Make<StateLightingController>();
            SettingsStore store = Store();
            using (new SettingsApplier(store, null, _log.Add))
            {
                store.AmbientOcclusion = AmbientOcclusionStrength.Soft;
                Assert.AreEqual(AmbientOcclusionStrength.Soft, lighting.AmbientOcclusion);

                store.AmbientOcclusion = AmbientOcclusionStrength.Off;
                Assert.AreEqual(AmbientOcclusionStrength.Off, lighting.AmbientOcclusion);
                Assert.IsTrue(_log.Exists(l => l.Contains("ambient occlusion off")), string.Join(" | ", _log));
            }
        }

        [Test]
        public void ApplyScene_SetsCameraAndLighting_FromTheStore()
        {
            var orbit = Make<OrbitCamera>();
            var lighting = Make<StateLightingController>();
            float orbitBase = orbit.OrbitSensitivity;
            var storage = new MemorySettingsStorage(SettingsFixtures.File(_defaults));
            SettingsStore store = Store(storage);
            using (var applier = new SettingsApplier(store, null, _log.Add))
            {
                applier.ApplyScene();

                Assert.AreEqual(orbitBase * _defaults.CameraSpeedMax / 100f, orbit.OrbitSensitivity, 1e-6f);
                Assert.AreEqual(AmbientOcclusionStrength.Soft, lighting.AmbientOcclusion);
            }
        }

        [Test]
        public void DisposedApplier_StopsListening()
        {
            SettingsStore store = Store();
            var applier = new SettingsApplier(store, null, _log.Add);
            applier.ApplyUi();
            applier.Dispose();

            store.UiScale = 150;

            Assert.AreEqual(1f, ClayUi.UserScale, 1e-6f);
        }

        // ---- Launch overrides ----

        [Test]
        public void LaunchArguments_ParseScaleMotionAndAo()
        {
            SettingsLaunchOverrides overrides = SettingsLaunchOverrides.Parse(
                new[] { "Game.exe", "--ui-scale", "125", "--reduce-motion", "--ao", "soft" }, _defaults, _log.Add);

            Assert.AreEqual(125, overrides.UiScale);
            Assert.IsTrue(overrides.ReduceMotion);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, overrides.AmbientOcclusion);
            Assert.IsEmpty(_log);
        }

        [Test]
        public void LaunchArguments_BadValues_AreIgnoredAndReported()
        {
            SettingsLaunchOverrides overrides = SettingsLaunchOverrides.Parse(
                new[] { "Game.exe", "--ui-scale", "300", "--ao", "--hide-hud" }, _defaults, _log.Add);

            Assert.IsNull(overrides.UiScale);
            Assert.IsNull(overrides.AmbientOcclusion);
            Assert.IsFalse(overrides.ReduceMotion);
            Assert.AreEqual(2, _log.Count, string.Join(" | ", _log));
        }

        [Test]
        public void LaunchOverrides_WinOverTheStore_AndAreNeverSaved()
        {
            var lighting = Make<StateLightingController>();
            var storage = new MemorySettingsStorage();
            SettingsStore store = Store(storage);
            var overrides = new SettingsLaunchOverrides(150, true, AmbientOcclusionStrength.Off);
            using (var applier = new SettingsApplier(store, overrides, _log.Add))
            {
                applier.ApplyUi();
                applier.ApplyScene();

                Assert.AreEqual(1.5f, ClayUi.UserScale, 1e-6f);
                Assert.IsTrue(ClayUi.ReduceMotion);
                Assert.AreEqual(AmbientOcclusionStrength.Off, lighting.AmbientOcclusion);
                Assert.AreEqual(_defaults.UiScale, store.UiScale, "the store keeps the player's value");
                Assert.AreEqual(0, storage.Writes, "an override never writes the file");
            }
        }

        // ---- AC-7: camera speed multipliers ----

        [Test]
        public void OrbitAndZoomAt50And200Percent_ScaleTheSpeedByThatFactor()
        {
            var orbit = Make<OrbitCamera>();
            float orbitBase = orbit.OrbitSensitivity;
            float zoomBase = orbit.ZoomSensitivity;

            orbit.SetOrbitSpeedPercent(50);
            orbit.SetZoomSpeedPercent(200);
            Assert.AreEqual(orbitBase * 0.5f, orbit.OrbitSensitivity, 1e-6f);
            Assert.AreEqual(zoomBase * 2f, orbit.ZoomSensitivity, 1e-6f);

            orbit.SetOrbitSpeedPercent(200);
            orbit.SetZoomSpeedPercent(50);
            Assert.AreEqual(orbitBase * 2f, orbit.OrbitSensitivity, 1e-6f);
            Assert.AreEqual(zoomBase * 0.5f, orbit.ZoomSensitivity, 1e-6f);
        }

        [Test]
        public void OrbitCamera_At100Percent_KeepsTheSerializedBase()
        {
            var orbit = Make<OrbitCamera>();
            var serialized = new SerializedObject(orbit);

            Assert.AreEqual(serialized.FindProperty("_orbitSensitivity").floatValue, orbit.OrbitSensitivity, 1e-6f);
            Assert.AreEqual(serialized.FindProperty("_zoomSensitivity").floatValue, orbit.ZoomSensitivity, 1e-6f);
        }

        // ---- AC-6: Soft is a lower SSAO strength from the lighting data ----

        [Test]
        public void LightingData_SoftIntensity_IsAboveZeroAndBelowFull()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Lighting/LightingProfiles.json");
            LightingProfileSet profiles = LightingProfileSet.Parse(asset.text);

            Assert.Greater(profiles.SsaoSoftIntensity, 0f);
            Assert.Less(profiles.SsaoSoftIntensity, profiles.SsaoIntensity);
        }

        [Test]
        public void ConstrainedQuality_AppliesOff_AndSaysSetByQuality()
        {
            var lighting = Make<StateLightingController>();
            lighting.SetQuality(LightingQuality.Constrained);
            SettingsStore store = Store();
            using (var applier = new SettingsApplier(store, null, _log.Add))
            {
                applier.ApplyLighting(lighting);

                Assert.IsTrue(lighting.AmbientOcclusionLocked);
                Assert.AreEqual(AmbientOcclusionStrength.Off, lighting.AmbientOcclusion);
                Assert.IsTrue(_log.Exists(l => l.Contains("(set by quality)")), string.Join(" | ", _log));
            }
        }
    }
}
