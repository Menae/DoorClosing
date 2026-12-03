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

        [Test]
        public void ShowcaseDraw_PreservesIntroductionsPairsAndExtensions()
        {
            ConfigureOverloadNights();
            Object Asset(string n) => AssetDatabase.LoadMainAssetAtPath("Assets/Data/" + n + ".asset");
            string Label(Object beat) => (string)CampaignSaveTests.Get(beat, "DebugLabel");
            using var setup = new SerializedObject(campaign);
            var pool = setup.FindProperty("showcases");
            var worlds = new[] { "lure_blackout", "lure_daylight", "lure_snow" }.Select(Asset).ToArray();
            pool.arraySize = worlds.Length;
            for (int i = 0; i < worlds.Length; i++) pool.GetArrayElementAtIndex(i).objectReferenceValue = worlds[i];
            var fourth = setup.FindProperty("nights").GetArrayElementAtIndex(4);
            var abrupt = Asset("entrapment_abrupt");
            fourth.FindPropertyRelative("firstEntrapment").objectReferenceValue = abrupt;
            fourth.FindPropertyRelative("laterEntrapment").objectReferenceValue = Asset("entrapment_slow");
            var pairs = fourth.FindPropertyRelative("confusablePairs");
            pairs.arraySize = 1;
            var members = pairs.GetArrayElementAtIndex(0).FindPropertyRelative("requiredVariants");
            members.arraySize = 2;
            members.GetArrayElementAtIndex(0).objectReferenceValue = abrupt;
            members.GetArrayElementAtIndex(1).objectReferenceValue = originals[2];
            var seen = new HashSet<string>();
            foreach (float chance in new[] { 0f, 1f })
            {
                setup.FindProperty("showcaseChance").floatValue = chance;
                setup.ApplyModifiedPropertiesWithoutUndo();
                for (int night = 1; night <= 4; night++)
                {
                    Call("RestoreNight", night);
                    for (int trial = 0; trial < 32; trial++)
                    {
                        Call("StartAttempt");
                        int home = Count("HomeRide");
                        Assert.That(home, Is.InRange(night + 2, night + 3));
                        if (night == 3) Assert.That(Label((Object)Call("FirstDeparture")), Is.EqualTo(Label(Asset("overload_single"))));
                        Call("ExtendReturn", 3);
                        var plan = Enumerable.Range(0, home + 2).Select(_ => (Object)Call("TakeEncounter")).ToArray();
                        Assert.That(Call("TakeEncounter"), Is.Null);
                        var hits = plan.Where(b => worlds.Any(w => Label(w) == Label(b))).ToArray();
                        Assert.That(hits.Length, Is.LessThanOrEqualTo(night == 1 || chance == 0 ? 0 : 1));
                        foreach (var beat in hits)
                        {
                            seen.Add(Label(beat));
                            Assert.That((int)CampaignSaveTests.Get(beat, "DisplayFloor"), Is.EqualTo(8));
                            Assert.That((bool)CampaignSaveTests.Get(beat, "LureCueVisibleOnOpening"), Is.True);
                        }
                        if (night == 1) Assert.That(Label(plan[0]), Is.EqualTo(Label(originals[0])));
                        if (night != 4) continue;
                        Assert.That(Label(plan[0]), Is.EqualTo(Label(abrupt)));
                        Assert.That(plan.Count(b => Label(b) == Label(originals[2])), Is.EqualTo(1));
                        for (int i = 1; i < plan.Length; i++) Assert.That(Category(plan[i]), Is.Not.EqualTo(Category(plan[i-1])));
                    }
                }
            }
            Assert.That(seen, Is.EquivalentTo(worlds.Select(Label)));
        }

        [UnityTest, Category("Slow")]
        public IEnumerator OtherHomeDraw_KeepsPhysicalArrivalCountAndFamilySpacing()
        {
            ConfigureOverloadNights();
            using var setup = new SerializedObject(campaign);
            var variants = setup.FindProperty("otherHomes");
            variants.arraySize = 2;
            for (int i = 0; i < 2; i++)
                variants.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(
                    "Assets/Data/other_home_" + (i == 0 ? 5 : 3) + ".asset");
            var nights = setup.FindProperty("nights");
            var fourth = nights.GetArrayElementAtIndex(4);
            fourth.FindPropertyRelative("firstEntrapment").objectReferenceValue =
                AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_abrupt.asset");
            fourth.FindPropertyRelative("laterEntrapment").objectReferenceValue =
                AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_slow.asset");
            for (int night = 1; night <= 4; night++)
            {
                Call("RestoreNight", night);
                var seen = new HashSet<int>();
                var positions = new HashSet<int>();
                foreach (float chance in new[] { 0f, 1f })
                {
                    nights.GetArrayElementAtIndex(night).FindPropertyRelative("otherHomeChance").floatValue = chance;
                    setup.ApplyModifiedPropertiesWithoutUndo();
                    for (int attempt = 0; attempt < 64; attempt++)
                    {
                        Call("StartAttempt");
                        int home = Count("HomeRide");
                        Call("ExtendReturn", 2);
                        int occurrences = 0;
                        bool lastOther = false;
                        string lastCategory = "";
                        for (int ride = 1; ride < home + 2; ride++)
                        {
                            var beat = (Object)Call("TakeEncounter");
                            int floor = (int)CampaignSaveTests.Get(beat, "DisplayFloor");
                            bool other = (bool)CampaignSaveTests.Get(beat, "IsOtherHome");
                            if (other)
                            {
                                Assert.That(lastCategory, Is.Not.EqualTo("Lure"));
                                Assert.That(ride, Is.InRange(2, home - 1));
                                Assert.That(Call("GetLureFollowUp", beat), Is.Null);
                                seen.Add(floor);
                                positions.Add(ride);
                                occurrences++;
                            }
                            if (lastOther) Assert.That(Category(beat), Is.Not.EqualTo("Lure"));
                            if (night == 2 && occurrences != 0 && ride == home - 1)
                                Assert.That(Category(beat), Is.EqualTo("Hijack"), "Keep the authored final hijack");
                            lastOther = other;
                            lastCategory = Category(beat);
                        }
                        Assert.That(Call("TakeEncounter"), Is.Null);
                        Assert.That(occurrences, Is.LessThanOrEqualTo(chance == 0 || night == 1 ? 0 : 1));
                        yield return null;
                    }
                }
                if (night >= 2) Assert.That(seen, Is.EquivalentTo(new[] { 3, 5 }));
                if (night == 2) Assert.That(positions, Is.EquivalentTo(new[] { 2 }));
            }
        }

        [UnityTest]
        public IEnumerator FourthNight_EntrapmentOrderAndOneConfusablePairSurviveExtensions()
        {
            ConfigureOverloadNights();
            var abrupt = AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_abrupt.asset");
            var slow = AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_slow.asset");
            using (var settings = new SerializedObject(campaign))
            {
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("firstEntrapment").objectReferenceValue = abrupt;
                night.FindPropertyRelative("laterEntrapment").objectReferenceValue = slow;
                var pairs = night.FindPropertyRelative("confusablePairs");
                pairs.arraySize = 1;
                var members = pairs.GetArrayElementAtIndex(0).FindPropertyRelative("requiredVariants");
                members.arraySize = 2;
                members.GetArrayElementAtIndex(0).objectReferenceValue = abrupt;
                members.GetArrayElementAtIndex(1).objectReferenceValue = originals[2];
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            Call("RestoreNight", 4);
            var laterSlots = new HashSet<int>();
            var cutoffRides = new HashSet<int>();
            string Label(Object definition) => (string)CampaignSaveTests.Get(definition, "DebugLabel");
            for (int trial = 0; trial < 48; trial++)
            {
                Call("StartAttempt");
                var homeRide = Count("HomeRide");
                cutoffRides.Add(homeRide);
                Call("ExtendReturn", 3);
                var chosen = new List<Object>();
                for (int ride = 1; ride < homeRide + 3; ride++)
                    chosen.Add((Object)Call("TakeEncounter"));
                var labels = chosen.Select(Label).ToList();
                Assert.That(labels[0], Is.EqualTo(Label(abrupt)));
                int laterRide = labels.IndexOf(Label(slow)) + 1;
                Assert.That(laterRide, Is.InRange(homeRide / 2 + 1, homeRide - 1));
                laterSlots.Add(laterRide);
                Assert.That(labels.Count(label => label == Label(abrupt)), Is.EqualTo(1));
                Assert.That(labels.Count(label => label == Label(slow)), Is.EqualTo(1));
                Assert.That(labels.Count(label => label == Label(originals[2])), Is.EqualTo(1));
                Assert.That(labels.Take(homeRide - 1), Does.Contain(Label(originals[3])));
                for (int i = 1; i < chosen.Count; i++)
                    Assert.That(Category(chosen[i]), Is.Not.EqualTo(Category(chosen[i - 1])),
                        $"Night 4 repeated a category on ride {i + 1}: {string.Join(", ", labels)}");
                Assert.That(Call("TakeEncounter"), Is.Null);
                yield return null;
            }
            Assert.That(cutoffRides, Is.EquivalentTo(new[] { 6, 7 }));
            Assert.That(laterSlots.Count, Is.GreaterThan(1));
        }

        [Test]
        public void FourthNight_WeightsSelectExactlyOnePairWithoutAddingRides()
        {
            ConfigureOverloadNights();
            Object Asset(string name) => AssetDatabase.LoadMainAssetAtPath("Assets/Data/" + name + ".asset");
            string Label(Object definition) => (string)CampaignSaveTests.Get(definition, "DebugLabel");
            var abrupt = Asset("entrapment_abrupt");
            var slow = Asset("entrapment_slow");
            var wire = Asset("provocation_wire");
            Assert.That(wire, Is.Not.Null);
            using var settings = new SerializedObject(campaign);
            var night = settings.FindProperty("nights").GetArrayElementAtIndex(4);
            night.FindPropertyRelative("firstEntrapment").objectReferenceValue = abrupt;
            night.FindPropertyRelative("laterEntrapment").objectReferenceValue = slow;
            var parallels = night.FindPropertyRelative("confusablePairs");
            parallels.arraySize = 2;
            var first = parallels.GetArrayElementAtIndex(0);
            var second = parallels.GetArrayElementAtIndex(1);
            static void SetPair(SerializedProperty pair, Object a, Object b)
            {
                var members = pair.FindPropertyRelative("requiredVariants");
                members.arraySize = 2;
                members.GetArrayElementAtIndex(0).objectReferenceValue = a;
                members.GetArrayElementAtIndex(1).objectReferenceValue = b;
            }
            SetPair(first, abrupt, originals[2]);
            SetPair(second, wire, originals[5]);
            var otherHomes = settings.FindProperty("otherHomes");
            otherHomes.arraySize = 1;
            otherHomes.GetArrayElementAtIndex(0).objectReferenceValue = Asset("other_home_5");
            night.FindPropertyRelative("otherHomeChance").floatValue = .35f;
            Call("RestoreNight", 4);
            foreach (var weights in new[] { new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
            {
                first.FindPropertyRelative("weight").floatValue = weights.x;
                second.FindPropertyRelative("weight").floatValue = weights.y;
                settings.ApplyModifiedPropertiesWithoutUndo();
                int wires = 0;
                int otherHomeCount = 0;
                bool unselectedInPlan = false, unselectedInExtension = false;
                int trials = weights.x == 0 ? 768 : 128;
                for (int trial = 0; trial < trials; trial++)
                {
                    Call("StartAttempt");
                    int homeRide = Count("HomeRide");
                    Assert.That(homeRide, Is.InRange(6, 7));
                    Call("ExtendReturn", 3);
                    var chosen = new List<Object>();
                    for (int ride = 1; ride < homeRide + 3; ride++) chosen.Add((Object)Call("TakeEncounter"));
                    Assert.That(Call("TakeEncounter"), Is.Null);
                    foreach (var beat in chosen) Assert.That(beat, Is.Not.Null);
                    var labels = chosen.Select(Label).ToList();
                    Assert.That(labels[0], Is.EqualTo(Label(abrupt)));
                    Assert.That(labels.Count(label => label == Label(slow)), Is.EqualTo(1));
                    Assert.That(labels.Take(homeRide - 1), Does.Contain(Label(originals[3])));
                    bool wireDrawn = labels.Contains(Label(wire));
                    string unselectedHijack = Label(wireDrawn ? originals[2] : originals[5]);
                    unselectedInPlan |= labels.Take(homeRide - 1).Contains(unselectedHijack);
                    unselectedInExtension |= labels.Skip(homeRide - 1).Contains(unselectedHijack);
                    if (wireDrawn)
                    {
                        wires++;
                        Assert.That(labels[1], Is.EqualTo(Label(wire)));
                        Assert.That(labels.Count(label => label == Label(wire)), Is.EqualTo(1));
                        if (chosen.Take(homeRide - 1).Any(beat => (bool)CampaignSaveTests.Get(beat, "IsOtherHome")))
                            otherHomeCount++;
                    }
                    Assert.That(labels.Take(homeRide - 1).Count(label => label == Label(wireDrawn ? originals[5] : originals[2])),
                        Is.EqualTo(1));
                    Assert.That(labels.Skip(homeRide - 1), Does.Not.Contain(Label(wireDrawn ? originals[5] : originals[2])));
                    var families = chosen.Select(Category).ToArray();
                    var floors = chosen.Select(beat => (int)CampaignSaveTests.Get(beat, "DisplayFloor")).ToArray();
                    for (int i = 1; i < chosen.Count; i++)
                        if (families[i - 1] == "Hijack")
                            Assert.That(families[i] == "Lure" && floors[i] == 8, Is.True,
                                $"No eighth-floor landing after ride {i}: {string.Join(", ", labels)}");
                    if (families.Zip(families.Skip(1), (a, b) => a == b).Any(repeated => repeated))
                    {
                        // The extension can leave two calls and a recovery after
                        // all reserved slots have been filled. Keep separation
                        // whenever the same draws permit it.
                        int requiredHijack = labels.IndexOf(Label(wireDrawn ? originals[5] : originals[2]));
                        Assert.That(CanSeparateFamilies(labels, families, floors, homeRide - 1,
                            labels.IndexOf(Label(slow)), labels.IndexOf(Label(wire)), requiredHijack,
                            labels.IndexOf(Label(originals[3]))), Is.False, string.Join(", ", labels));
                    }
                }
                Assert.That(unselectedInPlan, Is.True, "The other hijack can fill a scheduled ride");
                Assert.That(unselectedInExtension, Is.True, "The other hijack can fill an extra ride");
                if (weights.x == 0)
                {
                    Assert.That(wires, Is.EqualTo(trials));
                    double frequency = (double)otherHomeCount / trials;
                    TestContext.WriteLine($"Second pair: other home in {otherHomeCount}/{trials} attempts ({frequency:P1}).");
                    Assert.That(frequency, Is.InRange(.28, .42));
                }
                else if (weights.y == 0) Assert.That(wires, Is.Zero);
                else Assert.That(wires, Is.InRange(36, 92));
            }
        }

        private static bool CanSeparateFamilies(IReadOnlyList<string> labels, string[] families, int[] floors,
            int baseCount, int laterStop, int wire, int requiredHijack, int markedLure)
        {
            return Place(1, 0, 1); // The introductory entrapment stays on ride one.

            bool Place(int slot, int previous, int placed)
            {
                if (slot == baseCount && (placed & (1 << markedLure)) == 0) return false;
                if (slot == labels.Count) return true;
                for (int candidate = 1; candidate < labels.Count; candidate++)
                {
                    int bit = 1 << candidate;
                    if ((placed & bit) != 0 || families[candidate] == families[previous]) continue;
                    if (families[previous] == "Hijack" && (families[candidate] != "Lure" || floors[candidate] != 8)) continue;
                    if (candidate == wire && slot != 1 ||
                        candidate == laterStop && (slot < (baseCount + 1) / 2 || slot >= baseCount) ||
                        slot >= baseCount && (candidate == requiredHijack || families[candidate] == "Lure" && floors[candidate] != 8))
                        continue;
                    if (Place(slot + 1, candidate, placed | bit)) return true;
                }
                return false;
            }
        }

        [Test]
        public void FourthNight_IntercomResponsesAdvanceAcrossAttemptsAndResetWithTheNight()
        {
            Call("RestoreNight", 4);
            Call("StartAttempt");
            Assert.That(Call("RegisterIntercomAnswer"), Is.EqualTo(0));
            Call("ResetAttempt");
            Call("StartAttempt");
            Assert.That(Call("RegisterIntercomAnswer"), Is.EqualTo(1));
            Assert.That(Call("RegisterIntercomAnswer"), Is.EqualTo(2));
            Assert.That(Call("RegisterIntercomAnswer"), Is.EqualTo(2));
            Call("RestoreNight", 4);
            Call("StartAttempt");
            Assert.That(Call("RegisterIntercomAnswer"), Is.EqualTo(0));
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
