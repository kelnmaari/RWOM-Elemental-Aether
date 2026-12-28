using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.ElementalAether
{
    public enum ElementalKind : byte
    {
        None = 0,
        Fire = 1,
        Frost = 2,
        Lightning = 3,
        Gale = 4
    }

    public enum ElementalPumpFilter : byte
    {
        Auto = 0,
        Off = 1,
        Fire = 2,
        Frost = 3,
        Lightning = 4,
        Gale = 5
    }

    public struct ElementalCell
    {
        public float fire;
        public float frost;
        public float lightning;
        public float gale;

        public bool IsEmpty => fire < 0.01f && frost < 0.01f && lightning < 0.01f && gale < 0.01f;

        public float Get(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => fire,
            ElementalKind.Frost => frost,
            ElementalKind.Lightning => lightning,
            ElementalKind.Gale => gale,
            _ => 0f
        };

        public ElementalKind Dominant(out float strength)
        {
            ElementalKind best = ElementalKind.None;
            strength = 0f;
            if (fire > strength) { strength = fire; best = ElementalKind.Fire; }
            if (frost > strength) { strength = frost; best = ElementalKind.Frost; }
            if (lightning > strength) { strength = lightning; best = ElementalKind.Lightning; }
            if (gale > strength) { strength = gale; best = ElementalKind.Gale; }
            return best;
        }
    }

    public static class ElementalAetherUtility
    {
        public const float InfuseThreshold = 0.25f;
        public const float InfuseConsumeAmount = 0.30f;
        public const float ExposureThreshold = 0.25f;
        public const float LegacyElementalUnitsPerCrystal = 180f;

        public const string DefFire = "TM_EA_Impurity_Fire";
        public const string DefFrost = "TM_EA_Impurity_Frost";
        public const string DefLightning = "TM_EA_Impurity_Lightning";
        public const string DefGale = "TM_EA_Impurity_Gale";

        public static string ImpurityDefName(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => DefFire,
            ElementalKind.Frost => DefFrost,
            ElementalKind.Lightning => DefLightning,
            ElementalKind.Gale => DefGale,
            _ => null
        };

        public static int GetSlot(ElementalKind kind)
        {
            string dn = ImpurityDefName(kind);
            return dn != null ? TMAetherImpurityRegistry.GetSlotIndex(dn) : -1;
        }

        public static ElementalKind KindFromLegacyPumpFilter(ElementalPumpFilter filter) => filter switch
        {
            ElementalPumpFilter.Fire => ElementalKind.Fire,
            ElementalPumpFilter.Frost => ElementalKind.Frost,
            ElementalPumpFilter.Lightning => ElementalKind.Lightning,
            ElementalPumpFilter.Gale => ElementalKind.Gale,
            _ => ElementalKind.None
        };

        public static string CrystalDefName(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => "TM_EA_Crystal_Fire",
            ElementalKind.Frost => "TM_EA_Crystal_Frost",
            ElementalKind.Lightning => "TM_EA_Crystal_Lightning",
            ElementalKind.Gale => "TM_EA_Crystal_Gale",
            _ => null
        };

        public static string HediffDefName(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => "TM_EA_FireAetherHD",
            ElementalKind.Frost => "TM_EA_FrostAetherHD",
            ElementalKind.Lightning => "TM_EA_LightningAetherHD",
            ElementalKind.Gale => "TM_EA_GaleAetherHD",
            _ => null
        };

        public static string Label(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => "TM_EA_Fire".TranslateSimple(),
            ElementalKind.Frost => "TM_EA_Frost".TranslateSimple(),
            ElementalKind.Lightning => "TM_EA_Lightning".TranslateSimple(),
            ElementalKind.Gale => "TM_EA_Gale".TranslateSimple(),
            _ => "TM_EA_None".TranslateSimple()
        };

        public static Color ColorFor(ElementalKind kind) => kind switch
        {
            ElementalKind.Fire => new Color(1.00f, 0.42f, 0.14f),
            ElementalKind.Frost => new Color(0.32f, 0.85f, 1.00f),
            ElementalKind.Lightning => new Color(0.72f, 0.56f, 1.00f),
            ElementalKind.Gale => new Color(0.58f, 0.96f, 0.84f),
            _ => Color.white
        };

        public static Texture2D OverlayIcon
        {
            get
            {
                if (cachedIcon == null)
                    cachedIcon = ContentFinder<Texture2D>.Get("Items/ElementalAether/Crystal_Frost", false) ?? BaseContent.BadTex;
                return cachedIcon;
            }
        }
        private static Texture2D cachedIcon;
    }

    public sealed class ElementalAetherSettings : ModSettings
    {
        public static ElementalAetherSettings Instance;

        public bool enabled = true;
        public bool showInImpuritiesOverlay = true;
        public bool infuseCrystallizer = true;
        public bool applyPawnExposure = true;
        public bool frostSlowsSpoilage = true;
        public float hotRoomTemp = 40f;
        public float coldRoomTemp = -5f;
        public float strongWindSpeed = 1.15f;
        public float emissionMultiplier = 1.0f;
        public float overlayOpacity = 0.55f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref showInImpuritiesOverlay, "showInImpuritiesOverlay", true);
            Scribe_Values.Look(ref infuseCrystallizer, "infuseCrystallizer", true);
            Scribe_Values.Look(ref applyPawnExposure, "applyPawnExposure", true);
            Scribe_Values.Look(ref frostSlowsSpoilage, "frostSlowsSpoilage", true);
            Scribe_Values.Look(ref hotRoomTemp, "hotRoomTemp", 40f);
            Scribe_Values.Look(ref coldRoomTemp, "coldRoomTemp", -5f);
            Scribe_Values.Look(ref strongWindSpeed, "strongWindSpeed", 1.15f);
            Scribe_Values.Look(ref emissionMultiplier, "emissionMultiplier", 1.0f);
            Scribe_Values.Look(ref overlayOpacity, "overlayOpacity", 0.55f);
        }
    }

    public sealed class ElementalAetherMod : Mod
    {
        public ElementalAetherMod(ModContentPack content) : base(content)
        {
            ElementalAetherSettings.Instance = GetSettings<ElementalAetherSettings>();
        }

        public override string SettingsCategory() => "RWoM: Elemental Aether";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var s = ElementalAetherSettings.Instance ??= GetSettings<ElementalAetherSettings>();
            var l = new Listing_Standard();
            l.Begin(inRect);
            l.CheckboxLabeled("TM_EA_Set_Enabled".Translate(), ref s.enabled);
            l.CheckboxLabeled("TM_EA_Set_Infuse".Translate(), ref s.infuseCrystallizer);
            l.CheckboxLabeled("TM_EA_Set_Exposure".Translate(), ref s.applyPawnExposure);
            l.CheckboxLabeled("TM_EA_Set_Spoilage".Translate(), ref s.frostSlowsSpoilage);
            l.Gap(8f);
            l.Label("TM_EA_Set_HotTemp".Translate(Mathf.RoundToInt(s.hotRoomTemp)));
            s.hotRoomTemp = Mathf.Round(l.Slider(s.hotRoomTemp, 25f, 80f));
            l.Label("TM_EA_Set_ColdTemp".Translate(Mathf.RoundToInt(s.coldRoomTemp)));
            s.coldRoomTemp = Mathf.Round(l.Slider(s.coldRoomTemp, -35f, 10f));
            l.Label("TM_EA_Set_Wind".Translate(s.strongWindSpeed.ToString("F2")));
            s.strongWindSpeed = (float)Math.Round(l.Slider(s.strongWindSpeed, 0.50f, 2.50f), 2);
            l.Label("TM_EA_Set_EmitMult".Translate(s.emissionMultiplier.ToString("F2")));
            s.emissionMultiplier = (float)Math.Round(l.Slider(s.emissionMultiplier, 0.25f, 3.00f), 2);
            l.Gap(8f);
            if (l.ButtonText("TM_EA_Set_Reset".Translate()))
            {
                s.enabled = true;
                s.showInImpuritiesOverlay = true;
                s.infuseCrystallizer = true;
                s.applyPawnExposure = true;
                s.frostSlowsSpoilage = true;
                s.hotRoomTemp = 40f;
                s.coldRoomTemp = -5f;
                s.strongWindSpeed = 1.15f;
                s.emissionMultiplier = 1.0f;
                s.overlayOpacity = 0.55f;
            }
            l.End();
        }
    }

    /// <summary>
    /// Drives elemental source emission, thermal/weather modifiers, pawn exposure, and frost preservation
    /// directly inside the core RWoM ViscousAetherSolver channels (slots 4..7).
    /// Also performs a one-time migration for saves created before unification.
    /// </summary>
    public sealed class MapComponent_ElementalAether : MapComponent
    {
        private const int SourceIntervalTicks = 120;
        private const int PawnAndFoodIntervalTicks = 250;

        // One-time migration buffers from pre-unification saves
        private bool migratedToCoreSlots;
        private List<int> legacyKeys;
        private List<float> legacyFire;
        private List<float> legacyFrost;
        private List<float> legacyLightning;
        private List<float> legacyGale;
        private List<string> legacyPureOnlyCryst;
        private List<string> legacyPumpIds;
        private List<int> legacyPumpModes;
        private List<string> legacyOutletIds;
        private List<int> legacyOutletModes;
        private List<string> legacyCrystIds;
        private List<int> legacyCrystKinds;
        private List<float> legacyCrystUnits;

        public MapComponent_ElementalAether(Map map) : base(map)
        {
        }

        public static MapComponent_ElementalAether For(Map map)
        {
            return map?.GetComponent<MapComponent_ElementalAether>();
        }

        private ViscousAetherSolver GetSolver()
        {
            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            if (solver != null)
                solver.EnsureChannelCapacity();
            return solver;
        }

        public ElementalCell GetCell(IntVec3 c)
        {
            if (!c.InBounds(map)) return default;
            var solver = GetSolver();
            if (solver == null || !solver.InBounds(c.x, c.z)) return default;
            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(c.x, c.z));
            int sF = ElementalAetherUtility.GetSlot(ElementalKind.Fire);
            int sFr = ElementalAetherUtility.GetSlot(ElementalKind.Frost);
            int sL = ElementalAetherUtility.GetSlot(ElementalKind.Lightning);
            int sG = ElementalAetherUtility.GetSlot(ElementalKind.Gale);
            return new ElementalCell
            {
                fire = sF >= 0 ? s.GetImpurity(sF) : 0f,
                frost = sFr >= 0 ? s.GetImpurity(sFr) : 0f,
                lightning = sL >= 0 ? s.GetImpurity(sL) : 0f,
                gale = sG >= 0 ? s.GetImpurity(sG) : 0f
            };
        }

        public void AddElement(IntVec3 c, ElementalKind kind, float amount)
        {
            if (kind == ElementalKind.None || amount <= 0f || !c.InBounds(map)) return;
            var solver = GetSolver();
            int slot = ElementalAetherUtility.GetSlot(kind);
            if (solver == null || slot < 0 || !solver.InBounds(c.x, c.z)) return;
            solver.AddImpurityImmediate(solver.CellToIndex(c.x, c.z), slot, amount);
        }

        public void AddElementRadial(IntVec3 center, float radius, ElementalKind kind, float centerAmount)
        {
            if (kind == ElementalKind.None || centerAmount <= 0f || !center.InBounds(map)) return;
            var solver = GetSolver();
            int slot = ElementalAetherUtility.GetSlot(kind);
            if (solver == null || slot < 0) return;
            int n = GenRadial.NumCellsInRadius(radius);
            for (int i = 0; i < n; i++)
            {
                IntVec3 c = center + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || !solver.InBounds(c.x, c.z)) continue;
                float dist = (c - center).LengthHorizontal;
                float falloff = Mathf.Clamp01(1f - dist / (radius + 0.5f));
                if (falloff > 0.05f)
                    solver.AddImpurityImmediate(solver.CellToIndex(c.x, c.z), slot, centerAmount * falloff);
            }
        }

        public ElementalKind SampleDominantForThing(Thing t, out float strength)
        {
            strength = 0f;
            if (t == null || !t.Spawned || t.Map != map)
                return ElementalKind.None;

            float sumFire = 0f, sumFrost = 0f, sumLight = 0f, sumGale = 0f;
            int samples = 0;
            foreach (IntVec3 c in t.OccupiedRect())
            {
                var ec = GetCell(c);
                sumFire += ec.fire;
                sumFrost += ec.frost;
                sumLight += ec.lightning;
                sumGale += ec.gale;
                samples++;
            }
            if (t.def.hasInteractionCell && t.InteractionCell.InBounds(map))
            {
                var ec = GetCell(t.InteractionCell);
                sumFire += ec.fire;
                sumFrost += ec.frost;
                sumLight += ec.lightning;
                sumGale += ec.gale;
                samples++;
            }
            if (samples == 0) return ElementalKind.None;
            ElementalCell avg = new ElementalCell
            {
                fire = sumFire / samples,
                frost = sumFrost / samples,
                lightning = sumLight / samples,
                gale = sumGale / samples
            };
            return avg.Dominant(out strength);
        }

        public void ConsumeAroundThing(Thing t, ElementalKind kind, float amount)
        {
            if (t == null || !t.Spawned || kind == ElementalKind.None || amount <= 0f) return;
            var solver = GetSolver();
            int slot = ElementalAetherUtility.GetSlot(kind);
            if (solver == null || slot < 0) return;

            IntVec3 center = t.Position;
            foreach (IntVec3 c in t.OccupiedRect())
            {
                if (!c.InBounds(map) || !solver.InBounds(c.x, c.z)) continue;
                solver.ConsumeImpurityImmediate(solver.CellToIndex(c.x, c.z), slot, amount);
            }
            const float drawRadius = 2.6f;
            int n = GenRadial.NumCellsInRadius(drawRadius);
            for (int i = 0; i < n; i++)
            {
                IntVec3 c = center + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || t.OccupiedRect().Contains(c) || !solver.InBounds(c.x, c.z)) continue;
                float dist = (c - center).LengthHorizontal;
                float falloff = Mathf.Clamp01(1f - dist / (drawRadius + 0.6f));
                if (falloff <= 0.05f) continue;
                solver.ConsumeImpurityImmediate(solver.CellToIndex(c.x, c.z), slot, amount * 0.65f * falloff);
            }
        }

        private bool HasLegacyData()
        {
            return (legacyKeys != null && legacyKeys.Count > 0)
                || (legacyPureOnlyCryst != null && legacyPureOnlyCryst.Count > 0)
                || (legacyPumpIds != null && legacyPumpIds.Count > 0)
                || (legacyOutletIds != null && legacyOutletIds.Count > 0)
                || (legacyCrystIds != null && legacyCrystIds.Count > 0);
        }

        private void ClearLegacyData()
        {
            legacyKeys = null;
            legacyFire = null;
            legacyFrost = null;
            legacyLightning = null;
            legacyGale = null;
            legacyPureOnlyCryst = null;
            legacyPumpIds = null;
            legacyPumpModes = null;
            legacyOutletIds = null;
            legacyOutletModes = null;
            legacyCrystIds = null;
            legacyCrystKinds = null;
            legacyCrystUnits = null;
        }

        private void TryMigrateLegacyData()
        {
            if (migratedToCoreSlots) return;
            var solver = GetSolver();
            if (solver == null) return;

            if (!HasLegacyData())
            {
                migratedToCoreSlots = true;
                return;
            }

            int sF = ElementalAetherUtility.GetSlot(ElementalKind.Fire);
            int sFr = ElementalAetherUtility.GetSlot(ElementalKind.Frost);
            int sL = ElementalAetherUtility.GetSlot(ElementalKind.Lightning);
            int sG = ElementalAetherUtility.GetSlot(ElementalKind.Gale);

            int migratedCells = 0;
            if (legacyKeys != null && legacyFire != null && legacyFrost != null && legacyLightning != null && legacyGale != null)
            {
                int n = Math.Min(legacyKeys.Count, Math.Min(legacyFire.Count, Math.Min(legacyFrost.Count, Math.Min(legacyLightning.Count, legacyGale.Count))));
                for (int i = 0; i < n; i++)
                {
                    IntVec3 c = map.cellIndices.IndexToCell(legacyKeys[i]);
                    if (!c.InBounds(map) || !solver.InBounds(c.x, c.z)) continue;
                    int sIdx = solver.CellToIndex(c.x, c.z);
                    if (sF >= 0 && legacyFire[i] > 0.01f) solver.AddImpurityImmediate(sIdx, sF, legacyFire[i]);
                    if (sFr >= 0 && legacyFrost[i] > 0.01f) solver.AddImpurityImmediate(sIdx, sFr, legacyFrost[i]);
                    if (sL >= 0 && legacyLightning[i] > 0.01f) solver.AddImpurityImmediate(sIdx, sL, legacyLightning[i]);
                    if (sG >= 0 && legacyGale[i] > 0.01f) solver.AddImpurityImmediate(sIdx, sG, legacyGale[i]);
                    migratedCells++;
                }
            }

            // Build lookup maps for building ThingID -> legacy settings
            var pureOnlySet = legacyPureOnlyCryst != null ? new HashSet<string>(legacyPureOnlyCryst) : null;
            var pumpMap = new Dictionary<string, ElementalPumpFilter>();
            if (legacyPumpIds != null && legacyPumpModes != null)
            {
                int pn = Math.Min(legacyPumpIds.Count, legacyPumpModes.Count);
                for (int i = 0; i < pn; i++)
                    if (!string.IsNullOrEmpty(legacyPumpIds[i]))
                        pumpMap[legacyPumpIds[i]] = (ElementalPumpFilter)legacyPumpModes[i];
            }
            var outletMap = new Dictionary<string, ElementalPumpFilter>();
            if (legacyOutletIds != null && legacyOutletModes != null)
            {
                int on = Math.Min(legacyOutletIds.Count, legacyOutletModes.Count);
                for (int i = 0; i < on; i++)
                    if (!string.IsNullOrEmpty(legacyOutletIds[i]))
                        outletMap[legacyOutletIds[i]] = (ElementalPumpFilter)legacyOutletModes[i];
            }
            var crystBufMap = new Dictionary<string, (ElementalKind kind, float units)>();
            if (legacyCrystIds != null && legacyCrystKinds != null && legacyCrystUnits != null)
            {
                int cn = Math.Min(legacyCrystIds.Count, Math.Min(legacyCrystKinds.Count, legacyCrystUnits.Count));
                for (int i = 0; i < cn; i++)
                {
                    if (!string.IsNullOrEmpty(legacyCrystIds[i]) && legacyCrystUnits[i] > 0.01f && legacyCrystKinds[i] > 0)
                        crystBufMap[legacyCrystIds[i]] = ((ElementalKind)legacyCrystKinds[i], legacyCrystUnits[i]);
                }
            }

            int migratedBuildings = 0;
            var buildings = map.listerBuildings?.allBuildingsColonist;
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null) continue;
                    string id = b.ThingID;

                    var pump = b.GetComp<CompAetherPump>();
                    if (pump != null && pumpMap.TryGetValue(id, out var pf))
                    {
                        ElementalKind k = ElementalAetherUtility.KindFromLegacyPumpFilter(pf);
                        if (k != ElementalKind.None)
                        {
                            pump.SelectedFluidDefName = ElementalAetherUtility.ImpurityDefName(k);
                            migratedBuildings++;
                        }
                    }

                    var outlet = b.GetComp<CompAetherOutlet>();
                    if (outlet != null && outletMap.TryGetValue(id, out var of))
                    {
                        if (outlet.TargetFilter != AetherFluidSelection.PureManaOnly)
                        {
                            ElementalKind k = ElementalAetherUtility.KindFromLegacyPumpFilter(of);
                            if (k != ElementalKind.None)
                            {
                                outlet.TargetFilterDefName = ElementalAetherUtility.ImpurityDefName(k);
                                migratedBuildings++;
                            }
                        }
                    }

                    var cryst = b.GetComp<CompAetherCrystallizer>();
                    if (cryst != null)
                    {
                        if (pureOnlySet != null && pureOnlySet.Contains(id) && cryst.TargetFilter == AetherFluidSelection.Any)
                        {
                            cryst.TargetFilter = AetherFluidSelection.PureManaOnly;
                            migratedBuildings++;
                        }
                        if (crystBufMap.TryGetValue(id, out var cb) && cryst.ActiveBatchSlot == -2 && !cryst.IsFormingCrystal)
                        {
                            int slot = ElementalAetherUtility.GetSlot(cb.kind);
                            if (slot >= 0)
                            {
                                float frac = Mathf.Clamp01(cb.units / ElementalAetherUtility.LegacyElementalUnitsPerCrystal);
                                float scaled = Mathf.Min(frac * cryst.Props.unitsPerCrystal, cryst.Props.unitsPerCrystal * 0.99f);
                                if (scaled > 0.05f)
                                {
                                    var savedFilter = cryst.TargetFilter;
                                    var savedDef = cryst.TargetFilterDefName;
                                    cryst.SetFilter(AetherFluidSelection.AllImpurities, ElementalAetherUtility.ImpurityDefName(cb.kind));
                                    cryst.AcceptFluidFromPipe(slot, scaled);
                                    cryst.SetFilter(savedFilter, savedDef);
                                    migratedBuildings++;
                                }
                            }
                        }
                    }
                }
            }

            migratedToCoreSlots = true;
            ClearLegacyData();
            Log.Message($"[RWoM: Elemental Aether] Migrated legacy save data into core AetherFlow channels (cells={migratedCells}, buildings={migratedBuildings}).");
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            TryMigrateLegacyData();
            if (ElementalAetherSettings.Instance?.enabled ?? true)
                SampleSources();
        }

        public override void MapComponentTick()
        {
            if (!(ElementalAetherSettings.Instance?.enabled ?? true)) return;
            if (!migratedToCoreSlots)
                TryMigrateLegacyData();

            int tick = Find.TickManager?.TicksGame ?? 0;
            if (tick <= 0) return;

            if (tick % SourceIntervalTicks == 0)
            {
                SampleSources();
                ApplyThermalAndGaleInteractions();
            }

            if (tick % PawnAndFoodIntervalTicks == 0)
            {
                if (ElementalAetherSettings.Instance?.applyPawnExposure ?? true)
                    ApplyPawnExposure();
                if (ElementalAetherSettings.Instance?.frostSlowsSpoilage ?? true)
                    ApplyFrostPreservation();
            }
        }

        private void SampleSources()
        {
            var s = ElementalAetherSettings.Instance;
            float mult = s != null ? Mathf.Clamp(s.emissionMultiplier, 0.25f, 3.0f) : 1.0f;
            float hotTemp = s?.hotRoomTemp ?? 40f;
            float coldTemp = s?.coldRoomTemp ?? -5f;
            float strongWind = s?.strongWindSpeed ?? 1.15f;

            // 1. Active Fire -> Fire aether
            var fires = map.listerThings?.ThingsOfDef(ThingDefOf.Fire);
            if (fires != null && fires.Count > 0)
            {
                int cap = Math.Min(fires.Count, 50);
                for (int i = 0; i < cap; i++)
                {
                    var f = fires[i];
                    if (f != null && f.Spawned)
                        AddElementRadial(f.Position, 1.9f, ElementalKind.Fire, 0.22f * mult);
                }
            }

            // 1b. Lit TorchLamps & Campfires -> gentle Fire aether
            var buildings = map.listerBuildings?.allBuildingsColonist;
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null || !b.Spawned) continue;
                    string dn = b.def.defName;
                    if (dn == "TorchLamp" || dn == "Campfire")
                    {
                        var refuel = b.GetComp<CompRefuelable>();
                        if (refuel == null || refuel.HasFuel)
                            AddElementRadial(b.Position, dn == "Campfire" ? 2.1f : 1.4f, ElementalKind.Fire, (dn == "Campfire" ? 0.18f : 0.10f) * mult);
                    }
                }
            }

            // 2. Hot / Cold rooms via RegionGrid.AllRooms
            var allRooms = map.regionGrid?.AllRooms;
            if (allRooms != null)
            {
                for (int i = 0; i < allRooms.Count; i++)
                {
                    Room room = allRooms[i];
                    if (room == null || room.PsychologicallyOutdoors || room.CellCount <= 0) continue;
                    float temp = room.Temperature;
                    if (temp >= hotTemp)
                    {
                        float strength = Mathf.Clamp((temp - hotTemp) / 35f * 0.16f + 0.08f, 0.06f, 0.24f) * mult;
                        EmitInRoom(room, ElementalKind.Fire, strength, 40);
                    }
                    else if (temp <= coldTemp)
                    {
                        float strength = Mathf.Clamp((coldTemp - temp) / 25f * 0.16f + 0.08f, 0.06f, 0.24f) * mult;
                        EmitInRoom(room, ElementalKind.Frost, strength, 40);
                    }
                }
            }

            // 3. Strong wind outdoors -> Gale aether
            float wind = map.windManager?.WindSpeed ?? 0f;
            if (wind >= strongWind && buildings != null)
            {
                float galePulse = Mathf.Clamp((wind - strongWind) * 0.20f + 0.09f, 0.07f, 0.26f) * mult;
                int emitted = 0;
                for (int i = 0; i < buildings.Count && emitted < 24; i++)
                {
                    Building b = buildings[i];
                    if (b == null || !b.Spawned || b.Position.Roofed(map)) continue;
                    if (b.def.defName.StartsWith("TM_AetherCrystallizer", StringComparison.Ordinal) ||
                        b.def.defName == "TM_EA_LightningRod" ||
                        (i % 5 == 0))
                    {
                        AddElementRadial(b.Position, 2.2f, ElementalKind.Gale, galePulse);
                        emitted++;
                    }
                }
            }

            // 4. Outdoor snowing subzero -> gentle Frost around crystallizers
            if ((map.weatherManager?.curWeather?.snowRate ?? 0f) > 0.2f && map.mapTemperature.OutdoorTemp <= -5f && buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null || !b.Spawned || b.Position.Roofed(map)) continue;
                    if (b.def.defName.StartsWith("TM_AetherCrystallizer", StringComparison.Ordinal))
                        AddElementRadial(b.Position, 1.9f, ElementalKind.Frost, 0.15f * mult);
                }
            }
        }

        private void EmitInRoom(Room room, ElementalKind kind, float amount, int maxSamples)
        {
            int count = 0;
            foreach (IntVec3 c in room.Cells)
            {
                if (!c.InBounds(map) || !c.Standable(map)) continue;
                AddElement(c, kind, amount);
                if (++count >= maxSamples) break;
            }
        }

        /// <summary>
        /// Lightweight pass on top of the core solver: steam puffs where Pyro &amp; Cryo clash,
        /// opposing-temperature fade in rooms that warmed up / cooled down, and Gale dispersing base miasma.
        /// </summary>
        private void ApplyThermalAndGaleInteractions()
        {
            var solver = GetSolver();
            if (solver == null) return;

            int sF = ElementalAetherUtility.GetSlot(ElementalKind.Fire);
            int sFr = ElementalAetherUtility.GetSlot(ElementalKind.Frost);
            int sG = ElementalAetherUtility.GetSlot(ElementalKind.Gale);
            if (sF < 0 || sFr < 0 || sG < 0) return;

            var s = ElementalAetherSettings.Instance;
            float hotTemp = s?.hotRoomTemp ?? 40f;
            float coldTemp = s?.coldRoomTemp ?? -5f;
            float outdoorTemp = map.mapTemperature?.OutdoorTemp ?? 15f;

            float[] fArr = solver.ReadImpurity(sF);
            float[] frArr = solver.ReadImpurity(sFr);
            float[] gArr = solver.ReadImpurity(sG);
            int width = solver.Width;
            int count = solver.CellCount;
            int puffsLeft = 18;

            for (int idx = 0; idx < count; idx++)
            {
                float f = fArr[idx];
                float fr = frArr[idx];
                float g = gArr[idx];
                if (f < 0.03f && fr < 0.03f && g < 0.08f) continue;

                IntVec3 c = new IntVec3(idx % width, 0, idx / width);
                if (puffsLeft > 0 && f > 0.08f && fr > 0.08f && !c.Fogged(map))
                {
                    FleckMaker.ThrowDustPuff(c.ToVector3Shifted(), map, 0.65f);
                    puffsLeft--;
                }

                Room room = c.GetRoom(map);
                float localTemp = (room != null && !room.PsychologicallyOutdoors) ? room.Temperature : outdoorTemp;
                if (f >= 0.03f && localTemp < hotTemp - 10f)
                    solver.ConsumeImpurityImmediate(idx, sF, f * 0.14f);
                if (fr >= 0.03f && localTemp > coldTemp + 10f)
                    solver.ConsumeImpurityImmediate(idx, sFr, fr * 0.14f);

                if (g >= 0.15f)
                {
                    float purge = g * 0.06f;
                    for (int coreSlot = 0; coreSlot < TMAetherImpurityRegistry.CoreChannelCount; coreSlot++)
                    {
                        float cv = solver.ReadImpurity(coreSlot)[idx];
                        if (cv > 0.02f)
                            solver.ConsumeImpurityImmediate(idx, coreSlot, Mathf.Min(cv, purge));
                    }
                }
            }
        }

        private void ApplyPawnExposure()
        {
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null || pawns.Count == 0) return;

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;
                var ec = GetCell(p.Position);
                if (ec.IsEmpty) continue;

                ElementalKind dom = ec.Dominant(out float strength);
                if (dom == ElementalKind.None || strength < ElementalAetherUtility.ExposureThreshold) continue;

                string hdName = ElementalAetherUtility.HediffDefName(dom);
                HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail(hdName);
                if (hd == null) continue;

                Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(hd);
                float targetSev = Mathf.Clamp01(strength);
                if (existing == null)
                {
                    existing = HediffMaker.MakeHediff(hd, p);
                    existing.Severity = Mathf.Min(0.25f, targetSev);
                    p.health.AddHediff(existing);
                }
                else
                {
                    existing.Severity = Mathf.Clamp01(Mathf.Lerp(existing.Severity, targetSev, 0.35f));
                }
            }
        }

        private void ApplyFrostPreservation()
        {
            var solver = GetSolver();
            int sFr = ElementalAetherUtility.GetSlot(ElementalKind.Frost);
            if (solver == null || sFr < 0) return;

            float[] frArr = solver.ReadImpurity(sFr);
            int width = solver.Width;
            int count = solver.CellCount;
            int checkedItems = 0;
            for (int idx = 0; idx < count && checkedItems < 120; idx++)
            {
                float frost = frArr[idx];
                if (frost < 0.35f) continue;
                IntVec3 c = new IntVec3(idx % width, 0, idx / width);
                var things = c.GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    if (things[j] is ThingWithComps twc)
                    {
                        CompRottable rot = twc.GetComp<CompRottable>();
                        if (rot != null && rot.Stage == RotStage.Fresh && rot.RotProgress > 0f)
                        {
                            float reduction = Mathf.Min(rot.RotProgress, PawnAndFoodIntervalTicks * 0.40f * frost);
                            rot.RotProgress -= reduction;
                            checkedItems++;
                        }
                    }
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref migratedToCoreSlots, "TM_EA_migratedCore", false);

            // Load legacy fields only for one-time migration; once migrated they are no longer written.
            if (!migratedToCoreSlots || Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe_Collections.Look(ref legacyKeys, "TM_EA_keys", LookMode.Value);
                Scribe_Collections.Look(ref legacyFire, "TM_EA_fire", LookMode.Value);
                Scribe_Collections.Look(ref legacyFrost, "TM_EA_frost", LookMode.Value);
                Scribe_Collections.Look(ref legacyLightning, "TM_EA_lightning", LookMode.Value);
                Scribe_Collections.Look(ref legacyGale, "TM_EA_gale", LookMode.Value);
                Scribe_Collections.Look(ref legacyPureOnlyCryst, "TM_EA_pureOnlyCryst", LookMode.Value);
                Scribe_Collections.Look(ref legacyPumpIds, "TM_EA_pumpIds", LookMode.Value);
                Scribe_Collections.Look(ref legacyPumpModes, "TM_EA_pumpModes", LookMode.Value);
                Scribe_Collections.Look(ref legacyOutletIds, "TM_EA_outletIds", LookMode.Value);
                Scribe_Collections.Look(ref legacyOutletModes, "TM_EA_outletModes", LookMode.Value);
                Scribe_Collections.Look(ref legacyCrystIds, "TM_EA_crystIds", LookMode.Value);
                Scribe_Collections.Look(ref legacyCrystKinds, "TM_EA_crystKinds", LookMode.Value);
                Scribe_Collections.Look(ref legacyCrystUnits, "TM_EA_crystUnits", LookMode.Value);
            }
        }
    }

    public sealed class CompProperties_LightningRod : CompProperties
    {
        public float attractRadius = 22f;
        public float chargeRadius = 2.9f;
        public float chargeAmount = 0.85f;
        public CompProperties_LightningRod() { compClass = typeof(CompLightningRod); }
    }

    public sealed class CompLightningRod : ThingComp
    {
        public CompProperties_LightningRod Props => (CompProperties_LightningRod)props;
        private int strikesAbsorbed;

        public void RecordStrike() => strikesAbsorbed++;

        public override string CompInspectStringExtra()
        {
            return "TM_EA_LightningRod_Inspect".Translate(strikesAbsorbed, Props.attractRadius.ToString("F0"));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref strikesAbsorbed, "TM_EA_strikes", 0);
        }
    }

    public enum ElementalSpellKind
    {
        FrostShard = 0,
        GaleBurst = 1
    }

    public sealed class CompProperties_ElementalSpellItem : CompProperties
    {
        public ElementalSpellKind spell = ElementalSpellKind.FrostShard;
        public int maxUses = 1;
        public bool requiresEquipped;
        public float range = 22f;
        public CompProperties_ElementalSpellItem() { compClass = typeof(CompElementalSpellItem); }
    }

    public sealed class CompElementalSpellItem : ThingComp
    {
        public CompProperties_ElementalSpellItem Props => (CompProperties_ElementalSpellItem)props;
        private int usesLeft = -1;

        public int UsesLeft
        {
            get
            {
                if (usesLeft < 0) usesLeft = Math.Max(1, Props.maxUses);
                return usesLeft;
            }
        }

        public override void PostPostMake()
        {
            base.PostPostMake();
            usesLeft = Math.Max(1, Props.maxUses);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            Pawn holder = parent.ParentHolder switch
            {
                Pawn_EquipmentTracker eq => eq.pawn,
                Pawn_InventoryTracker inv => inv.pawn,
                _ => null
            };
            if (holder == null || !holder.IsColonistPlayerControlled) yield break;
            if (Props.requiresEquipped && holder.equipment?.Primary != parent) yield break;

            yield return new Command_Action
            {
                defaultLabel = (Props.spell == ElementalSpellKind.FrostShard ? "TM_EA_CastFrost" : "TM_EA_CastGale").Translate(UsesLeft),
                defaultDesc = (Props.spell == ElementalSpellKind.FrostShard ? "TM_EA_CastFrostDesc" : "TM_EA_CastGaleDesc").Translate(),
                icon = parent.def.uiIcon,
                action = () =>
                {
                    var tp = new TargetingParameters
                    {
                        canTargetLocations = true,
                        canTargetPawns = true,
                        canTargetBuildings = false
                    };
                    Find.Targeter?.BeginTargeting(tp, target => CastAt(holder, target), holder);
                }
            };
        }

        private void CastAt(Pawn caster, LocalTargetInfo target)
        {
            if (caster?.Map == null || !target.IsValid) return;
            if (caster.Position.DistanceTo(target.Cell) > Props.range + 0.5f) return;

            Map map = caster.Map;
            if (Props.spell == ElementalSpellKind.FrostShard)
            {
                ThingDef projDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_EA_FrostShardProjectile");
                if (projDef != null)
                {
                    Projectile proj = (Projectile)GenSpawn.Spawn(projDef, caster.Position, map);
                    proj.Launch(caster, target, target, ProjectileHitFlags.All);
                }
                else
                {
                    ApplyFrostImpact(target.Cell, map, caster);
                }
            }
            else
            {
                ApplyGaleBurst(target.Cell, map);
            }

            if (usesLeft < 0) usesLeft = Math.Max(1, Props.maxUses);
            usesLeft--;
            if (usesLeft <= 0)
            {
                if (parent.stackCount > 1)
                {
                    parent.stackCount--;
                    usesLeft = Math.Max(1, Props.maxUses);
                }
                else
                {
                    parent.Destroy();
                }
            }
        }

        public static void ApplyFrostImpact(IntVec3 cell, Map map, Thing launcher)
        {
            if (map == null || !cell.InBounds(map)) return;
            MapComponent_ElementalAether.For(map)?.AddElementRadial(cell, 2.2f, ElementalKind.Frost, 0.55f);
            HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_EA_FrostAetherHD");
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(cell, map, 1.8f, true))
            {
                if (t is Pawn p && !p.Dead)
                {
                    if (t.Position == cell)
                        p.TakeDamage(new DamageInfo(DamageDefOf.Frostbite, 16f, 0.25f, -1f, launcher));
                    if (hd != null && p.health?.hediffSet != null)
                    {
                        Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(hd);
                        if (existing == null)
                        {
                            existing = HediffMaker.MakeHediff(hd, p);
                            existing.Severity = 0.65f;
                            p.health.AddHediff(existing);
                        }
                        else existing.Severity = Mathf.Clamp01(existing.Severity + 0.45f);
                    }
                }
            }
            FleckMaker.ThrowDustPuff(cell.ToVector3Shifted(), map, 1.4f);
        }

        public static void ApplyGaleBurst(IntVec3 center, Map map)
        {
            if (map == null || !center.InBounds(map)) return;
            MapComponent_ElementalAether.For(map)?.AddElementRadial(center, 3.5f, ElementalKind.Gale, 0.70f);
            var things = new List<Thing>();
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(center, map, 3.2f, true))
                things.Add(t);

            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t is Fire f && f.Spawned)
                {
                    f.Destroy();
                }
                else if (t is Pawn p && !p.Dead && p.Spawned)
                {
                    IntVec3 dir = p.Position - center;
                    if (dir == IntVec3.Zero) dir = IntVec3.East;
                    int dx = Math.Sign(dir.x);
                    int dz = Math.Sign(dir.z);
                    IntVec3 dest = p.Position + new IntVec3(dx * 2, 0, dz * 2);
                    if (dest.InBounds(map) && dest.Standable(map))
                        p.Position = dest;
                    else if ((p.Position + new IntVec3(dx, 0, dz)).InBounds(map) && (p.Position + new IntVec3(dx, 0, dz)).Standable(map))
                        p.Position = p.Position + new IntVec3(dx, 0, dz);
                    p.Notify_Teleported(false, true);
                }
            }
            FleckMaker.ThrowDustPuff(center.ToVector3Shifted(), map, 2.2f);
        }

        public override string CompInspectStringExtra()
        {
            return "TM_EA_UsesLeft".Translate(UsesLeft, Math.Max(1, Props.maxUses));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref usesLeft, "TM_EA_usesLeft", -1);
        }
    }

    public sealed class Projectile_EA_FrostShard : Projectile
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 pos = Position;
            base.Impact(hitThing, blockedByShield);
            if (!blockedByShield && map != null)
                CompElementalSpellItem.ApplyFrostImpact(pos, map, launcher);
        }
    }

    [StaticConstructorOnStartup]
    public static class ElementalAetherBootstrap
    {
        static ElementalAetherBootstrap()
        {
            var harmony = new Harmony("huginn.rwom.elementalaether");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message("[RWoM: Elemental Aether] Initialized on unified core AetherFlow impurity channels (slots 4..7).");
        }
    }

    [HarmonyPatch(typeof(WeatherEvent_LightningStrike), nameof(WeatherEvent_LightningStrike.DoStrike))]
    internal static class Patch_LightningStrike_ElementalAether
    {
        private static bool Prefix(ref IntVec3 strikeLoc, Map map)
        {
            if (map == null || Rand.Value > 0.65f) return true;
            var buildings = map.listerBuildings?.allBuildingsColonist;
            if (buildings == null) return true;

            CompLightningRod best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (b == null || !b.Spawned || b.def.defName != "TM_EA_LightningRod" || b.Position.Roofed(map)) continue;
                CompLightningRod rod = b.GetComp<CompLightningRod>();
                if (rod == null) continue;
                float d = strikeLoc.IsValid ? b.Position.DistanceTo(strikeLoc) : 0f;
                if (d <= rod.Props.attractRadius && d < bestDist)
                {
                    bestDist = d;
                    best = rod;
                }
            }
            if (best != null)
            {
                strikeLoc = best.parent.Position;
                best.RecordStrike();
                MapComponent_ElementalAether.For(map)?.AddElementRadial(
                    best.parent.Position, best.Props.chargeRadius, ElementalKind.Lightning, best.Props.chargeAmount);
            }
            return true;
        }

        private static void Postfix(IntVec3 strikeLoc, Map map)
        {
            if (map == null || !strikeLoc.IsValid) return;
            MapComponent_ElementalAether.For(map)?.AddElementRadial(strikeLoc, 2.5f, ElementalKind.Lightning, 0.85f);
        }
    }

    /// <summary>
    /// Optional ambient infusion: when a crystallizer finishes a Pure Mana batch while set to "Any"
    /// inside a strong elemental pocket (25%+), it infuses the resulting crystal directly.
    /// Explicitly setting "Pure Mana Only" ALWAYS yields a pure mana crystal.
    /// </summary>
    [HarmonyPatch(typeof(CompAetherCrystallizer), "SpawnCondensedCrystal")]
    internal static class Patch_AetherCrystallizer_SpawnCrystal
    {
        private static readonly FieldInfo TotalProducedField =
            AccessTools.Field(typeof(CompAetherCrystallizer), "totalCrystalsProduced");
        private static readonly FieldInfo LastProducedField =
            AccessTools.Field(typeof(CompAetherCrystallizer), "lastProducedCrystalDefName");

        private static bool Prefix(CompAetherCrystallizer __instance, int impuritySlot)
        {
            if (impuritySlot >= 0 || __instance?.parent?.Map == null) return true;
            if (!(ElementalAetherSettings.Instance?.infuseCrystallizer ?? true)) return true;
            if (__instance.TargetFilter != AetherFluidSelection.Any || !string.IsNullOrEmpty(__instance.TargetFilterDefName))
                return true;

            var ea = MapComponent_ElementalAether.For(__instance.parent.Map);
            if (ea == null) return true;

            ElementalKind dom = ea.SampleDominantForThing(__instance.parent, out float strength);
            if (dom == ElementalKind.None || strength < ElementalAetherUtility.InfuseThreshold) return true;

            string crystalDefName = ElementalAetherUtility.CrystalDefName(dom);
            ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail(crystalDefName);
            if (crystalDef == null) return true;

            ea.ConsumeAroundThing(__instance.parent, dom, ElementalAetherUtility.InfuseConsumeAmount);

            int total = (int)(TotalProducedField?.GetValue(__instance) ?? 0) + 1;
            TotalProducedField?.SetValue(__instance, total);
            LastProducedField?.SetValue(__instance, crystalDefName);

            Thing crystal = ThingMaker.MakeThing(crystalDef);
            crystal.stackCount = 1;
            IntVec3 dropCell = __instance.parent.InteractionCell.InBounds(__instance.parent.Map)
                ? __instance.parent.InteractionCell
                : __instance.parent.Position;
            GenPlace.TryPlaceThing(crystal, dropCell, __instance.parent.Map, ThingPlaceMode.Near);
            return false;
        }
    }
}
