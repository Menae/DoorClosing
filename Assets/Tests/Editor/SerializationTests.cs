using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GraduationProject.Tests.Editor
{
    public class SerializationTests
    {
        private static Assembly GameAssembly => AppDomain.CurrentDomain.GetAssemblies()
            .Single(a => a.GetName().Name == "Assembly-CSharp");

        [Test]
        public void Homecoming_GroupsAuthorTuningUnderTheFirstRoot()
        {
            const string scenePath = "Assets/Scenes/Homecoming.unity";
            var yamlComponents = Regex.Split(File.ReadAllText(scenePath), @"(?m)^--- ")
                .Where(block => block.StartsWith("!u!114 ")).ToArray();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                var tuningType = GameAssembly.GetType("ElevatorTuning", true);
                var tuning = roots.SelectMany(root => root.GetComponentsInChildren(tuningType, true)).Single();
                Assert.That(roots[0].name, Is.EqualTo("★調整"));
                Assert.That(roots[0].transform.Cast<Transform>().Select(child => child.name), Is.EqualTo(new[]
                {
                    "★エレベーターの調整", "Player", "演出調整_偽8階の廊下", "演出調整_空間ごとの設備音", "Homecoming Global Volume"
                }));
                Assert.That(tuning.transform, Is.SameAs(roots[0].transform.GetChild(0)));
                Assert.That(tuning.name, Is.EqualTo("★エレベーターの調整"));
                Assert.That(roots.Select(root => root.name), Does.Not.Contain("音・動作調整"));
                using (var serialized = new SerializedObject(tuning))
                {
                    var fields = tuningType.GetNestedType("SerializedFields");
                    foreach (var field in fields.GetFields(BindingFlags.Public | BindingFlags.Static))
                        Assert.That(serialized.FindProperty((string)field.GetRawConstantValue()), Is.Not.Null, field.Name);
                }

                void AssertFieldsRemoved(string type, params string[] fields)
                {
                    var componentType = GameAssembly.GetType(type, true);
                    var component = roots.SelectMany(root => root.GetComponentsInChildren(componentType, true)).Single();
                    var script = MonoScript.FromMonoBehaviour((MonoBehaviour)component);
                    string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script));
                    var yaml = yamlComponents.Single(block =>
                        block.Contains($"  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}"));
                    using var serialized = new SerializedObject(component);
                    foreach (var field in fields)
                    {
                        string name = $"{type}.{field}";
                        Assert.That(componentType.GetField(field, BindingFlags.Instance | BindingFlags.Public |
                            BindingFlags.NonPublic), Is.Null, name);
                        Assert.That(serialized.FindProperty(field), Is.Null, name);
                        Assert.That(yaml, Does.Not.Match($@"(?m)^  {Regex.Escape(field)}:"), name);
                    }
                }
                AssertFieldsRemoved("NormalJourneyController", "travelSeconds", "returnTravelSeconds", "emergencyStopSeconds");
                AssertFieldsRemoved("ElevatorController", "doorSlideSeconds");
                AssertFieldsRemoved("BeatStateMachine", "doorOpenSeconds", "doorCloseSeconds", "resolveSeconds", "representedTravelSeconds");
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void ExhibitionDraw_UsesSupportedUniqueVariantsWithAtMostOneSubtleEncounter()
        {
            var config = AssetDatabase.LoadMainAssetAtPath("Assets/Data/HomecomingExhibition.asset");
            Assert.That(config, Is.Not.Null);
            var draw = config.GetType().GetMethod("Draw");
            var supported = new[] { "lure_blackout", "lure_daylight", "lure_snow", "hijack", "hijack_space",
                "other_home_5", "other_home_3", "lure", "lure_wet" };
            var observed = new HashSet<string>();
            bool sawRunawayAndCeiling = false;
            var random = new System.Random(604);
            for (int i = 0; i < 1024; i++)
            {
                var plan = (UnityEngine.Object[][])draw.Invoke(config, new object[] { random });
                Assert.That(plan.Select(night => night.Length), Is.EqualTo(new[] { 0, 1, 2 }));
                var names = plan.SelectMany(night => night).Select(beat => beat.name).ToArray();
                Assert.That(names, Is.Unique);
                Assert.That(names.All(supported.Contains), Is.True);
                Assert.That(names.Count(name => name == "lure" || name == "lure_wet"), Is.LessThanOrEqualTo(1));
                sawRunawayAndCeiling |= names.Contains("hijack") && names.Contains("hijack_space");
                AssertRecoveryLandings(plan[2]);
                var families = names.Select(name => name.Split('_')[0]).ToArray();
                Assert.That(families[1], Is.Not.EqualTo(families[0]));
                Assert.That(families[2], Is.Not.EqualTo(families[1]));
                observed.UnionWith(names);
            }
            Assert.That(observed, Is.EquivalentTo(supported));
            Assert.That(sawRunawayAndCeiling, Is.True, "Runaway and ceiling can appear in the same playthrough.");
        }

        [Test]
        public void HomecomingDraw_KeepsRecoveryLandingsAcrossAuthoredMixedAndExtendedNights()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Homecoming.unity");
            try
            {
                const BindingFlags enabled = BindingFlags.Instance | BindingFlags.NonPublic;
                var campaignType = GameAssembly.GetType("HomecomingCampaign", true);
                var campaign = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren(campaignType, true)).Single();
                campaignType.GetField("random", enabled).SetValue(campaign, new System.Random(216));
                var queue = (System.Collections.IEnumerable)campaignType.GetField("upcoming", enabled).GetValue(campaign);
                void Invoke(string method, params object[] arguments) =>
                    campaignType.GetMethod(method, enabled).Invoke(campaign, arguments);
                for (int night = 0; night <= 4; night++)
                {
                    Invoke("RestoreNight", night);
                    for (int draw = 0; draw < 128; draw++)
                    {
                        Invoke("StartAttempt");
                        var plan = queue.Cast<UnityEngine.Object>().ToArray();
                        AssertRecoveryLandings(plan);
                        for (int i = 1; i < plan.Length; i++)
                            Assert.That(plan[i], Is.Not.SameAs(plan[i - 1]),
                                $"Night {night}, draw {draw}: {plan[i].name} repeats on rides {i} and {i + 1}");
                        if (night == 2 && plan.Length == 3)
                            Assert.That(plan.Select(Category), Is.EqualTo(new[] { "Provocation", "Provocation", "Hijack" }));
                        if (night == 0) continue;
                        Invoke("BeginRide");
                        var currentTarget = plan[0];
                        for (int extension = 0; extension < 4; extension++)
                        {
                            int count = queue.Cast<UnityEngine.Object>().Count();
                            Invoke("ExtendReturn", 1);
                            var extended = queue.Cast<UnityEngine.Object>().ToArray();
                            Assert.That(extended, Has.Length.EqualTo(count + 1));
                            if (Category(currentTarget) != "Hijack")
                                Assert.That(extended[0], Is.SameAs(currentTarget));
                            AssertRecoveryLandings(extended);
                        }
                    }
                }
                Invoke("RestoreNight", 2);
                var dequeue = queue.GetType().GetMethod("Dequeue");
                bool provocationMovedBeforeRecovery = false;
                for (int draw = 0; draw < 48; draw++)
                {
                    Invoke("StartAttempt");
                    while (queue.Cast<UnityEngine.Object>().Count() > 1)
                    {
                        Invoke("BeginRide");
                        dequeue.Invoke(queue, null);
                    }
                    Invoke("BeginRide");
                    var recovery = queue.Cast<UnityEngine.Object>().Single();
                    Invoke("ExtendReturn", 1);
                    var extended = queue.Cast<UnityEngine.Object>().ToArray();
                    Assert.That(extended, Does.Contain(recovery));
                    AssertRecoveryLandings(extended);
                    if (Category(extended[0]) == "Provocation")
                    {
                        Assert.That(extended[1], Is.SameAs(recovery));
                        provocationMovedBeforeRecovery = true;
                    }
                }
                Assert.That(provocationMovedBeforeRecovery, Is.True);
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static string Category(UnityEngine.Object beat) =>
            beat.GetType().GetProperty("Category").GetValue(beat).ToString();

        private static void AssertRecoveryLandings(UnityEngine.Object[] plan)
        {
            for (int i = 1; i < plan.Length; i++)
            {
                if (Category(plan[i - 1]) != "Hijack") continue;
                var next = plan[i];
                Assert.That(Category(next), Is.EqualTo("Lure"), $"{plan[i - 1].name} → {next.name}");
                Assert.That(next.GetType().GetProperty("DisplayFloor").GetValue(next), Is.EqualTo(8));
                Assert.That(next.GetType().GetProperty("DoorsStayClosed").GetValue(next), Is.False);
            }
        }

        [Test]
        public void ExhibitionRetry_UsesFreshDrawsAndKeepsTheLimitFromCompletedNights()
        {
            var config = AssetDatabase.LoadMainAssetAtPath("Assets/Data/HomecomingExhibition.asset");
            var draw = config.GetType().GetMethod("Draw");
            var drawNight = config.GetType().GetMethod("DrawNight", BindingFlags.Instance | BindingFlags.NonPublic);
            var random = new System.Random(105);
            bool IsSubtle(UnityEngine.Object beat) => beat.name is "lure" or "lure_wet";
            var plan = Enumerable.Range(0, 128)
                .Select(_ => (UnityEngine.Object[][])draw.Invoke(config, new object[] { random }))
                .First(candidate => IsSubtle(candidate[1][0]));
            var completed = plan[1];
            var observed = new HashSet<string>();
            bool repeated = false;
            for (int attempt = 0; attempt < 128; attempt++)
            {
                plan[2] = (UnityEngine.Object[])drawNight.Invoke(config, new object[] { random, 2, plan });
                Assert.That(plan[1], Is.SameAs(completed));
                Assert.That(plan[2], Has.Length.EqualTo(2));
                Assert.That(plan[2].Any(IsSubtle), Is.False);
                var families = plan[2].Select(beat => beat.name.Split('_')[0]).ToArray();
                Assert.That(families[0], Is.Not.EqualTo(families[1]));
                repeated |= !observed.Add(string.Join(",", plan[2].Select(beat => beat.name)));
            }
            Assert.That(observed.Count, Is.GreaterThan(1));
            Assert.That(repeated, Is.True);
        }

        [Test]
        public void ProjectBehaviours_HaveNoDuplicateSerializedFieldNames()
        {
            var collisions = new List<string>();
            foreach (var type in GameAssembly.GetTypes().Where(t => typeof(MonoBehaviour).IsAssignableFrom(t)))
            {
                var names = new HashSet<string>();
                for (var ancestor = type; ancestor != null && ancestor != typeof(MonoBehaviour); ancestor = ancestor.BaseType)
                foreach (var field in ancestor.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsStatic || field.IsInitOnly || field.IsDefined(typeof(NonSerializedAttribute))) continue;
                    if (!field.IsPublic && !field.IsDefined(typeof(SerializeField)) && !field.IsDefined(typeof(SerializeReference))) continue;
                    if (!names.Add(field.Name)) collisions.Add(type.Name + "." + field.Name);
                }
            }
            Assert.That(collisions, Is.Empty, "Unity cannot build components with duplicate serialized names.");
        }

        [Test]
        public void ExistingLurePrefab_PreservesBothSavedRevealColors()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Anomalies/Standin_Lure.prefab");
            Assert.That(prefab, Is.Not.Null);
            var component = prefab.GetComponent(GameAssembly.GetType("LureAnomaly", true));
            using (var serialized = new SerializedObject(component))
            {
                // Both entries were red in the pre-change YAML. Keep them distinct and preserved.
                Assert.That(serialized.FindProperty("revealColor").colorValue, Is.EqualTo(Color.red));
                Assert.That(serialized.FindProperty("hallwayRevealColor").colorValue, Is.EqualTo(Color.red));
            }
        }

        [TestCase("CommonFluorescent")]
        [TestCase("AgingFluorescent")]
        [TestCase("CabinLightPanel")]
        public void FixtureMaterials_UseTheirAuthoredEmission(string assetName)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/" + assetName + ".mat");
            Assert.That(material, Is.Not.Null);
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True,
                "A positive emission color alone leaves a URP Lit diffuser unlit.");
            Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(0));
            if (assetName == "AgingFluorescent")
                Assert.That(material.GetTexture("_EmissionMap"), Is.Not.Null);
        }

        // Columns: wait, open, close, floor, emergency stop, intercom, cross 802, touch 805.
        [TestCase("ZeroTravel", "Continue Ignore Ignore Ignore Stop Ring Ignore Ignore")]
        [TestCase("Travel", "Continue Ignore Ignore Ignore StopAndExtend RingAndExtend Ignore Ignore")]
        [TestCase("ZeroHome", "KeepOpen KeepOpen RetryArrival Ignore Ignore Ring Ignore Correct")]
        [TestCase("Home", "KeepOpen KeepOpen Depart Ignore Extend RingAndExtend Ignore Correct")]
        [TestCase("Lure", "Ignore Ignore Correct Ignore Wrong Wrong Wrong Wrong")]
        [TestCase("Provocation", "Correct Ignore Ignore Ignore Wrong Wrong Ignore Ignore")]
        [TestCase("Hijack", "Wrong Ignore Ignore Ignore Correct Wrong Ignore Ignore")]
        [TestCase("Overload", "RetryDeparture Hold Wrong Ignore Wrong Wrong LeaveUnresolved Ignore")]
        [TestCase("Entrapment", "Wrong Wrong Ignore Ignore Wrong Correct Ignore Ignore")]
        public void ResponseTable_CoversAllInputs(string situation, string expected)
        {
            var actions = new[] { "None", "PressOpen", "PressClose", "PressFloor", "PressEmergencyStop", "PressCall", "ExitCab", "TouchHomeDoor" };
            var row = expected.Split(' ');
            for (int i = 0; i < actions.Length; i++)
                Assert.That(Decide(situation, actions[i], true), Is.EqualTo(row[i]), situation + " / " + actions[i]);
        }

        [TestCase("Lure")]
        [TestCase("Provocation")]
        [TestCase("Hijack")]
        [TestCase("Overload")]
        [TestCase("Entrapment")]
        public void ResponseTable_IgnoresInputBeforeDecisiveCue(string situation)
        {
            foreach (string action in Enum.GetNames(GameAssembly.GetType("PlayerAction", true)))
                Assert.That(Decide(situation, action, false), Is.EqualTo("Ignore"), situation + " / " + action);
        }

        private static string Decide(string situation, string action, bool ready)
        {
            var evaluator = GameAssembly.GetType("ResponseEvaluator", true);
            var method = evaluator.GetMethod("Decide", BindingFlags.Static | BindingFlags.NonPublic);
            return method.Invoke(null, new[]
            {
                Enum.Parse(evaluator.GetNestedType("Situation", BindingFlags.NonPublic), situation),
                Enum.Parse(GameAssembly.GetType("PlayerAction", true), action),
                ready
            }).ToString();
        }

        [TestCase(5)]
        [TestCase(3)]
        public void OtherHomeData_UsesTheEntireLureInputRow(int floor)
        {
            var beat = AssetDatabase.LoadMainAssetAtPath($"Assets/Data/other_home_{floor}.asset");
            Assert.That(beat, Is.Not.Null);
            var type = beat.GetType();
            Assert.That(type.GetProperty("DisplayFloor").GetValue(beat), Is.EqualTo(floor));
            Assert.That(type.GetProperty("GraceSeconds").GetValue(beat), Is.EqualTo(11f));
            var decide = GameAssembly.GetType("ResponseEvaluator").GetMethod("DecideEncounter", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (string action in Enum.GetNames(GameAssembly.GetType("PlayerAction")))
            {
                object input = Enum.Parse(GameAssembly.GetType("PlayerAction"), action);
                string expected = action switch {
                    "PressClose" => "Correct",
                    "TouchHomeDoor" or "PressEmergencyStop" or "PressCall" => "Wrong",
                    _ => "Ignore"
                };
                Assert.That(decide.Invoke(null, new object[] { beat, input, true }).ToString(), Is.EqualTo(expected), action);
                Assert.That(decide.Invoke(null, new object[] { beat, input, false }).ToString(), Is.EqualTo("Ignore"), action);
            }
        }
    }
}
