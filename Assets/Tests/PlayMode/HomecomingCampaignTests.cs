#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GraduationProject.Tests
{
    public sealed class HomecomingCampaignTests
    {
        private GameObject root;
        private Component campaign;
        private Object[] originals;
        private static readonly string[] VariantNames = { "lure", "provocation", "hijack", "lure_wet", "provocation_voice", "hijack_space" };

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Campaign composition");
            campaign = root.AddComponent(GameAccess.Type("HomecomingCampaign"));
            originals = VariantNames.Select(n => AssetDatabase.LoadMainAssetAtPath("Assets/Data/" + n + ".asset")).ToArray();
            using var setup = new SerializedObject(campaign);
            for (int bank = 0; bank < 2; bank++)
            {
                var list = setup.FindProperty(bank == 0 ? "firstNight" : "secondNight");
                list.arraySize = 3;
                for (int i = 0; i < 3; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = originals[bank * 3 + i];
            }
            setup.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown() => Object.Destroy(root);

        private object Call(string name, params object[] args) => CampaignSaveTests.Call(campaign, name, args);
        private int Count(string name) => (int)CampaignSaveTests.Get(campaign, name);
        private static string Category(Object definition) => CampaignSaveTests.Get(definition, "Category").ToString();
        private static float Grace(Object definition) => (float)CampaignSaveTests.Get(definition, "GraceSeconds");

        [Test]
        public void ReturnRide_ExtensionsPreserveRegularRides_AndResetOnRetry()
        {
            Call("StartAttempt"); Call("BeginRide"); Call("ExtendReturn", 1);
            Assert.That(Count("HomeRide"), Is.EqualTo(1));
            Assert.That(Call("TakeEncounter"), Is.Null);
            Call("AdvanceNight");
            Call("StartAttempt"); Call("BeginRide");
            var baseHome = Count("HomeRide");
            Call("ExtendReturn", 1); Call("ExtendReturn", 1);
            Assert.That(Count("HomeRide"), Is.EqualTo(baseHome + 2));
            for (int i = 1; i < baseHome + 2; i++)
            {
                Assert.That(Call("TakeEncounter"), Is.Not.Null);
                Call("BeginRide");
            }
            Assert.That(Call("TakeEncounter"), Is.Null);
            Call("OfferReturn");
            Call("ExtendReturn", 2);
            Assert.That(Count("RemainingRides"), Is.EqualTo(2));
            Call("LeaveReturn");
            Call("BeginRide");
            Assert.That(Call("TakeEncounter"), Is.Not.Null, "First extra ride is an encounter");
            Call("BeginRide");
            Assert.That(Call("TakeEncounter"), Is.Null, "Second extra ride is the new arrival");
            Call("ResetAttempt");
            Assert.That(Count("CurrentRide"), Is.Zero);
            Assert.That(Count("HomeRide"), Is.Zero);
            Call("StartAttempt");
            Assert.That(Count("HomeRide"), Is.InRange(3, 4));
            Assert.That(Count("Attempt"), Is.EqualTo(2));
        }

        [Test]
        public void OverloadChain_RequiresMarkedLureAndIsLimitedToOncePerNight()
        {
            ConfigureOverloadNights();
            Call("RestoreNight", 3);
            Call("StartAttempt");
            Assert.That(Call("GetLureFollowUp", originals[0]), Is.Null, "Unmarked fake floor");
            Assert.That(Call("GetLureFollowUp", originals[3]), Is.Not.Null);
            Call("UseLureFollowUp");
            Assert.That(Call("GetLureFollowUp", originals[3]), Is.Null);
            Call("StartAttempt");
            Assert.That(Call("GetLureFollowUp", originals[3]), Is.Null, "The same night after a restart");
            Call("AdvanceNight");
            Assert.That(Call("GetLureFollowUp", originals[3]), Is.Not.Null, "A new night resets the allowance");
        }

        [UnityTest]
        public IEnumerator OverloadNightDraws_RandomizeTheMarkedArrivalAndPreserveTheFullRideCount()
        {
            ConfigureOverloadNights();
            for (int night = 3; night <= 4; night++)
            {
                Call("RestoreNight", night);
                var wetPositions = new HashSet<int>();
                var homeRides = new HashSet<int>();
                for (int trial = 0; trial < 32; trial++)
                {
                    Call("StartAttempt");
                    int homeRide = Count("HomeRide");
                    homeRides.Add(homeRide);
                    if (night == 3) Assert.That(Category((Object)Call("FirstDeparture")), Is.EqualTo("Overload"));
                    int firstWetRide = 0;
                    Object previous = null;
                    for (int ride = 1; ride < homeRide; ride++)
                    {
                        var selected = (Object)Call("TakeEncounter");
                        Assert.That(selected, Is.Not.Null);
                        Assert.That(selected, Is.Not.SameAs(previous), "No adjacent identical encounters");
                        if (firstWetRide == 0 && (string)CampaignSaveTests.Get(selected, "DebugLabel") ==
                            (string)CampaignSaveTests.Get(originals[3], "DebugLabel")) firstWetRide = ride;
                        previous = selected;
                    }
                    Assert.That(Call("TakeEncounter"), Is.Null);
                    Assert.That(firstWetRide, Is.InRange(night == 3 ? 2 : 1, homeRide - 1));
                    wetPositions.Add(firstWetRide);
                    yield return null;
                }
                Assert.That(homeRides, Is.EquivalentTo(new[] { night + 2, night + 3 }));
                Assert.That(wetPositions.Count, Is.GreaterThan(1));
            }
        }

        private void ConfigureOverloadNights()
        {
            using var settings = new SerializedObject(campaign);
            var nights = settings.FindProperty("nights");
            var third = nights.GetArrayElementAtIndex(3);
            third.FindPropertyRelative("firstDeparture").objectReferenceValue =
                AssetDatabase.LoadMainAssetAtPath("Assets/Data/overload_single.asset");
            var wetOverload = AssetDatabase.LoadMainAssetAtPath("Assets/Data/overload_wet.asset");
            third.FindPropertyRelative("lureFollowUp").objectReferenceValue = wetOverload;
            nights.GetArrayElementAtIndex(4).FindPropertyRelative("lureFollowUp").objectReferenceValue = wetOverload;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        [UnityTest]
        public IEnumerator NightDraw_RespectsRangesCategoryOrderAndGrace_PreservesAssets()
        {
            var json = originals.Select(EditorJsonUtility.ToJson).ToArray();
            var graceScales = new[] { 1f, .9f, .8f, .7f };
            for (int night = 1; night <= 4; night++)
            {
                Call("AdvanceNight");
                var homeRides = new HashSet<int>();
                var sequences = new HashSet<string>();
                Object[] previous = Array.Empty<Object>();
                for (int trial = 0; trial < 32; trial++)
                {
                    Call("StartAttempt");
                    int homeRide = Count("HomeRide");
                    homeRides.Add(homeRide);
                    var selected = new List<Object>();
                    for (int i = 1; i < homeRide; i++)
                    {
                        Call("BeginRide");
                        selected.Add((Object)Call("TakeEncounter"));
                    }
                    Assert.That(Call("TakeEncounter"), Is.Null);
                    var categories = selected.Select(Category).ToArray();
                    if (night == 1)
                    {
                        Assert.That(categories.First(), Is.EqualTo("Lure"));
                        Assert.That(categories.Last(), Is.EqualTo("Hijack"));
                    }
                    else if (night == 2)
                    {
                        Assert.That(categories.First(), Is.EqualTo("Provocation"));
                        Assert.That(categories.Count(c => c == "Provocation"), Is.EqualTo(2));
                    }
                    else Assert.That(categories.Distinct().Count(), Is.EqualTo(3));
                    for (int i = 1; i < selected.Count; i++) Assert.That(selected[i], Is.Not.SameAs(selected[i - 1]));
                    foreach (var definition in selected)
                    {
                        string label = (string)CampaignSaveTests.Get(definition, "DebugLabel");
                        var original = originals.Single(o => (string)CampaignSaveTests.Get(o, "DebugLabel") == label);
                        Assert.That(Grace(definition), Is.EqualTo(Grace(original) * graceScales[night - 1]).Within(.0001f));
                    }
                    sequences.Add(string.Join("|", selected.Select(x => CampaignSaveTests.Get(x, "DebugLabel"))));
                    yield return null;
                    Assert.That(previous.All(o => o == null), Is.True);
                    previous = selected.ToArray();
                }
                Assert.That(homeRides, Is.EquivalentTo(new[] { night + 2, night + 3 }));
                Assert.That(sequences.Count, Is.GreaterThan(2));
            }
            Assert.That(originals.Select(EditorJsonUtility.ToJson), Is.EqualTo(json));
        }
    }
}
#endif
