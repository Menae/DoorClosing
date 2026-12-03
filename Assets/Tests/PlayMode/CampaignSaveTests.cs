#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace GraduationProject.Tests
{
    public sealed class CampaignSaveTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private string directory;
        [SetUp] public void Setup() => directory = TestArtifactPaths.Reset("test-temp");
        [TearDown] public void TearDown() => TestArtifactPaths.RemoveTempOnSuccess(directory);
        private object Store() => Activator.CreateInstance(GameAccess.Type("CampaignSaveStore"), Flags, null, new object[] { directory, 65f }, null);
        internal static object Get(object instance, string property) => instance.GetType().GetProperty(property, Flags).GetValue(instance);
        internal static object Call(object instance, string method, params object[] args) => instance.GetType().GetMethod(method, Flags).Invoke(instance, args);
        internal static void Set(object instance, string field, object value) => instance.GetType().GetField(field, Flags).SetValue(instance, value);
        internal static T Field<T>(object instance, string field) => (T)instance.GetType().GetField(field, Flags).GetValue(instance);
        private static void Close(object store) => ((IDisposable)store).Dispose();

        [Serializable]
        private sealed class LegacyEnvelope
        {
            public int version = 1;
            public string kind = "progress";
            public string payload;
            public string checksum;
        }

        [Test] public void RoundTrip_Backup_IndependentBests_AndCompletionRecovery()
        {
            var store = Store();
            try
            {
                Assert.That(Get(store, "Available"), Is.True);
                var progress = Get(store, "Progress"); var profile = Get(store, "Profile");
                Set(progress,"hasRun",true); Set(progress,"night",4); Set(progress,"deaths",4); Set(progress,"elapsedSeconds",600d);
                Set(profile,"volume",.23f); Assert.That(Call(store,"SaveProfile"), Is.True);
                Assert.That(Call(store,"SaveProgress"), Is.True);
                Set(progress,"completed",true); Assert.That(Call(store,"SaveProgress"), Is.True);
                // Simulate a crash between completing progress and writing profile.
            }
            finally { Close(store); }
            store = Store();
            try
            {
                var progress = Get(store,"Progress"); var profile = Get(store,"Profile");
                Assert.That(Field<bool>(profile,"cleared"),Is.True); Assert.That(Field<float>(profile,"volume"),Is.EqualTo(.23f));
                Assert.That(Field<double>(profile,"bestSeconds"),Is.EqualTo(600)); Assert.That(Field<int>(profile,"bestDeaths"),Is.EqualTo(4));
                Set(progress,"elapsedSeconds",700d); Set(progress,"deaths",2); Call(profile,"RecordClear",progress);
                Assert.That(Field<double>(profile,"bestSeconds"),Is.EqualTo(600)); Assert.That(Field<int>(profile,"bestDeaths"),Is.EqualTo(2));
                Set(progress,"elapsedSeconds",500d); Set(progress,"deaths",8); Call(profile,"RecordClear",progress);
                Assert.That(Field<double>(profile,"bestSeconds"),Is.EqualTo(500)); Assert.That(Field<int>(profile,"bestDeaths"),Is.EqualTo(2));
                Assert.That(Call(store,"SaveProfile"),Is.True);
                Assert.That(File.Exists(Path.Combine(directory,"progress.json.bak")),Is.True);
                Assert.That(File.Exists(Path.Combine(directory,"profile.json.bak")),Is.True);
            }
            finally { Close(store); }
            store=Store(); try { Assert.That(Field<int>(Get(store,"Profile"),"bestDeaths"),Is.EqualTo(2)); } finally { Close(store); }
        }

        [TestCase("")]
        [TestCase("{broken")]
        [TestCase("{\"version\":99}")]
        public void UnreadableOrFutureProgress_AllowsFreshStart(string contents)
        {
            Directory.CreateDirectory(directory); string path=Path.Combine(directory,"progress.json"); File.WriteAllText(path,contents);
            var store=Store();
            try
            {
                Assert.That(Get(store,"Available"),Is.True);
                Assert.That(Field<bool>(Get(store,"Progress"),"hasRun"),Is.False);
                Assert.That(File.ReadAllText(path),Is.EqualTo(contents));
                Set(Get(store,"Progress"),"hasRun",true);
                Assert.That(Call(store,"SaveProgress"),Is.True);
                Assert.That(File.ReadAllText(path + ".bak"),Is.EqualTo(contents));
            }
            finally { Close(store); }
            store=Store();
            try { Assert.That(Field<bool>(Get(store,"Progress"),"hasRun"),Is.True); }
            finally { Close(store); }
        }

        [Test] public void ConcurrentStore_CannotOverwriteOwner_AndInterruptedPendingIsPreserved()
        {
            var owner=Store(); var other=Store();
            try
            {
                Assert.That(Get(other,"Available"),Is.False); Assert.That(Call(other,"SaveProfile"),Is.False);
                Assert.That(Call(owner,"SaveProgress"),Is.True);
                File.WriteAllText(Path.Combine(directory,"progress.json.pending-interrupted"),"incomplete");
            }
            finally { Close(other); Close(owner); }
            var reopened=Store();
            try { Assert.That(Get(reopened,"Available"),Is.True); Assert.That(Call(reopened,"SaveProgress"),Is.True); }
            finally { Close(reopened); }
            Assert.That(File.ReadAllText(Path.Combine(directory,"progress.json.pending-interrupted")),Is.EqualTo("incomplete"));
        }

        [Test]
        public void LegacyCompletedThirdNight_AllowsFreshStartAndPreservesBackup()
        {
            const string payload = "{\"hasRun\":true,\"completed\":true,\"night\":3,\"deaths\":2,\"elapsedSeconds\":500}";
            using var sha = SHA256.Create();
            var envelope = new LegacyEnvelope
            {
                payload = payload,
                checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)))
            };
            string original = JsonUtility.ToJson(envelope);
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "progress.json");
            File.WriteAllText(path, original);

            var store = Store();
            try
            {
                var progress = Get(store, "Progress");
                Assert.That(Get(store, "Available"), Is.True);
                Assert.That(Field<bool>(progress, "hasRun"), Is.False);
                Assert.That(Field<bool>(progress, "completed"), Is.False);
                Assert.That(Field<int>(progress, "night"), Is.Zero);
                Assert.That(Field<bool>(Get(store, "Profile"), "cleared"), Is.False);
                Set(progress, "hasRun", true);
                Assert.That(Call(store, "SaveProgress"), Is.True);
                Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(original));
            }
            finally { Close(store); }

            store = Store();
            try { Assert.That(Field<bool>(Get(store, "Progress"), "hasRun"), Is.True); }
            finally { Close(store); }
        }

        [Test] public void WriteFailure_AndChangedData_LeaveExistingSaveIntact()
        {
            var store=Store();
            try
            {
                Assert.That(Call(store,"SaveProgress"),Is.True);
                string path=Path.Combine(directory,"progress.json"); string original=File.ReadAllText(path);
                using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
                    Assert.That(Call(store,"SaveProgress"),Is.False);
                Assert.That(File.ReadAllText(path),Is.EqualTo(original));
            }
            finally { Close(store); }
            File.WriteAllText(Path.Combine(directory,"profile.json.bak"),"unknown backup");
            store=Store();
            try { Assert.That(Get(store,"Available"),Is.False); Assert.That(File.ReadAllText(Path.Combine(directory,"profile.json.bak")),Is.EqualTo("unknown backup")); }
            finally { Close(store); }
        }

        [Test] public void LegacyProfile_LoadsAndRoundTripsNewDisplaySettings()
        {
            WriteLegacyFullscreenProfile(directory, new Vector2Int(1280, 720));

            var store = Store();
            try
            {
                Assert.That(Get(store, "Available"), Is.True);
                var profile = Get(store, "Profile");
                Assert.That(Field<float>(profile, "volume"), Is.EqualTo(.4f));
                Assert.That(Field<int>(profile, "width"), Is.EqualTo(1280));
                Assert.That(Field<string>(profile, "quality"), Is.Null.Or.Empty);
                Assert.That(Field<bool>(profile, "showFps"), Is.False);
                Set(profile, "width", 1920);
                Set(profile, "height", 1200);
                Set(profile, "quality", "High");
                Set(profile, "showFps", true);
                Assert.That(Call(store, "SaveProfile"), Is.True);
            }
            finally { Close(store); }

            store = Store();
            try
            {
                Assert.That(Get(store, "Available"), Is.True);
                var profile = Get(store, "Profile");
                Assert.That(Field<int>(profile, "height"), Is.EqualTo(1200));
                Assert.That(Field<string>(profile, "quality"), Is.EqualTo("High"));
                Assert.That(Field<bool>(profile, "showFps"), Is.True);
            }
            finally { Close(store); }
        }

        internal static void WriteLegacyFullscreenProfile(string directory, Vector2Int size)
        {
            string payload = FormattableString.Invariant(
                $"{{\"sensitivity\":0.12,\"fov\":65,\"volume\":0.4,\"displaySet\":true,\"fullscreen\":true,\"width\":{size.x},\"height\":{size.y}}}");
            using var sha = SHA256.Create();
            var envelope = new LegacyEnvelope
            {
                kind = "profile",
                payload = payload,
                checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)))
            };
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "profile.json"), JsonUtility.ToJson(envelope));
        }
    }
}
#endif
