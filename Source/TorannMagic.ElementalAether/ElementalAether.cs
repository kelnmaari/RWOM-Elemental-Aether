using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;
using Verse.Sound;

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

        public void Add(ElementalKind kind, float amount)
        {
            switch (kind)
            {
                case ElementalKind.Fire: fire = Mathf.Clamp01(fire + amount); break;
                case ElementalKind.Frost: frost = Mathf.Clamp01(frost + amount); break;
                case ElementalKind.Lightning: lightning = Mathf.Clamp01(lightning + amount); break;
                case ElementalKind.Gale: gale = Mathf.Clamp01(gale + amount); break;
            }
        }

        public void Scale(float factor)
        {
            fire *= factor;
            frost *= factor;
            lightning *= factor;
            gale *= factor;
        }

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
            ElementalKind.Lightning => new Color(0.62f, 0.48f, 1.00f),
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
            l.CheckboxLabeled("TM_EA_Set_ShowInImp".Translate(), ref s.showInImpuritiesOverlay);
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
            l.Label("TM_EA_Set_Opacity".Translate(Mathf.RoundToInt(s.overlayOpacity * 100f)));
            s.overlayOpacity = (float)Math.Round(l.Slider(s.overlayOpacity, 0.15f, 0.90f), 2);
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

    public sealed class MapComponent_ElementalAether : MapComponent
    {
        public static bool ShowOverlay;

        public static bool ShouldDrawOverlay =>
            ShowOverlay
            || ((ElementalAetherSettings.Instance?.showInImpuritiesOverlay ?? true)
                && MapComponent_AetherFlow.ShowManaFlowOverlay
                && MapComponent_AetherFlow.OverlaySubMode == AetherOverlaySubMode.Impurities);

        private const int StepIntervalTicks = 120;
        private const int PawnAndFoodIntervalTicks = 250;
        private const int MaxActiveCells = 2400;

        private Dictionary<int, ElementalCell> cells = new Dictionary<int, ElementalCell>();
        private HashSet<string> pureOnlyCrystallizers = new HashSet<string>();

        private readonly List<int> keysBuffer = new List<int>(256);
        private readonly List<int> removeBuffer = new List<int>(64);
        private readonly Dictionary<int, ElementalCell> deltaBuffer = new Dictionary<int, ElementalCell>(256);
        private readonly HashSet<int> visitedRooms = new HashSet<int>();

        private int cellCountCache;
        private List<int> scribeKeys;
        private List<float> scribeFire;
        private List<float> scribeFrost;
        private List<float> scribeLightning;
        private List<float> scribeGale;
        private List<string> scribePureOnly;

        public int ActiveCellCount => cellCountCache;

        public MapComponent_ElementalAether(Map map) : base(map)
        {
        }

        public static MapComponent_ElementalAether For(Map map)
        {
            return map?.GetComponent<MapComponent_ElementalAether>();
        }

        public bool IsPureOnly(Thing crystallizer)
        {
            return crystallizer != null && pureOnlyCrystallizers.Contains(crystallizer.ThingID);
        }

        public void TogglePureOnly(Thing crystallizer)
        {
            if (crystallizer == null) return;
            if (!pureOnlyCrystallizers.Remove(crystallizer.ThingID))
                pureOnlyCrystallizers.Add(crystallizer.ThingID);
        }

        public ElementalCell GetCell(IntVec3 c)
        {
            if (!c.InBounds(map)) return default;
            return cells.TryGetValue(map.cellIndices.CellToIndex(c), out var ec) ? ec : default;
        }

        public void AddElement(IntVec3 c, ElementalKind kind, float amount)
        {
            if (kind == ElementalKind.None || amount <= 0f || !c.InBounds(map)) return;
            int idx = map.cellIndices.CellToIndex(c);
            if (!cells.TryGetValue(idx, out var ec))
            {
                if (cells.Count >= MaxActiveCells) return;
                ec = default;
            }
            ec.Add(kind, amount);
            cells[idx] = ec;
            cellCountCache = cells.Count;
        }

        public void AddElementRadial(IntVec3 center, float radius, ElementalKind kind, float centerAmount)
        {
            if (kind == ElementalKind.None || centerAmount <= 0f || !center.InBounds(map)) return;
            int n = GenRadial.NumCellsInRadius(radius);
            for (int i = 0; i < n; i++)
            {
                IntVec3 c = center + GenRadial.RadialPattern[i];
                if (!c.InBounds(map)) continue;
                float dist = (c - center).LengthHorizontal;
                float falloff = Mathf.Clamp01(1f - dist / (radius + 0.5f));
                if (falloff > 0.05f)
                    AddElement(c, kind, centerAmount * falloff);
            }
        }

        public ElementalKind SampleDominantForThing(Thing t, out float strength)
        {
            strength = 0f;
            if (t == null || !t.Spawned || t.Map != map || cells.Count == 0)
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
            foreach (IntVec3 c in t.OccupiedRect())
            {
                if (!c.InBounds(map)) continue;
                int idx = map.cellIndices.CellToIndex(c);
                if (!cells.TryGetValue(idx, out var ec)) continue;
                AddNegative(ref ec, kind, amount);
                if (ec.IsEmpty) cells.Remove(idx);
                else cells[idx] = ec;
            }
            cellCountCache = cells.Count;
        }

        private static void AddNegative(ref ElementalCell ec, ElementalKind kind, float amount)
        {
            switch (kind)
            {
                case ElementalKind.Fire: ec.fire = Mathf.Max(0f, ec.fire - amount); break;
                case ElementalKind.Frost: ec.frost = Mathf.Max(0f, ec.frost - amount); break;
                case ElementalKind.Lightning: ec.lightning = Mathf.Max(0f, ec.lightning - amount); break;
                case ElementalKind.Gale: ec.gale = Mathf.Max(0f, ec.gale - amount); break;
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if ((ElementalAetherSettings.Instance?.enabled ?? true) && cells.Count == 0)
                SampleSources();
        }

        public override void MapComponentTick()
        {
            if (!(ElementalAetherSettings.Instance?.enabled ?? true)) return;
            int tick = Find.TickManager?.TicksGame ?? 0;
            if (tick <= 0) return;

            if (tick % StepIntervalTicks == 0)
            {
                SampleSources();
                if (cells.Count > 0)
                    StepDiffusionAndReactions();
            }

            if (tick % PawnAndFoodIntervalTicks == 0 && cells.Count > 0)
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
                        AddElementRadial(f.Position, 1.9f, ElementalKind.Fire, 0.28f * mult);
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
                            AddElementRadial(b.Position, dn == "Campfire" ? 2.1f : 1.4f, ElementalKind.Fire, (dn == "Campfire" ? 0.22f : 0.12f) * mult);
                    }
                }
            }

            // 2. Hot / Cold rooms via RegionGrid.AllRooms (catches empty burning rooms and freezers reliably!)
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
                        float strength = Mathf.Clamp((temp - hotTemp) / 35f * 0.18f + 0.08f, 0.06f, 0.26f) * mult;
                        EmitInRoom(room, ElementalKind.Fire, strength, 40);
                    }
                    else if (temp <= coldTemp)
                    {
                        float strength = Mathf.Clamp((coldTemp - temp) / 25f * 0.18f + 0.09f, 0.07f, 0.26f) * mult;
                        EmitInRoom(room, ElementalKind.Frost, strength, 40);
                    }
                }
            }

            // 3. Strong wind outdoors -> Gale aether (sampled near player buildings / crystallizers)
            float wind = map.windManager?.WindSpeed ?? 0f;
            if (wind >= strongWind && buildings != null)
            {
                float galePulse = Mathf.Clamp((wind - strongWind) * 0.22f + 0.10f, 0.08f, 0.30f) * mult;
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
                        AddElementRadial(b.Position, 1.9f, ElementalKind.Frost, 0.16f * mult);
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

        private void StepDiffusionAndReactions()
        {
            keysBuffer.Clear();
            keysBuffer.AddRange(cells.Keys);
            deltaBuffer.Clear();
            removeBuffer.Clear();

            var aether = MapComponent_AetherFlow.For(map);
            float strongWind = ElementalAetherSettings.Instance?.strongWindSpeed ?? 1.15f;
            bool windy = (map.windManager?.WindSpeed ?? 0f) >= strongWind;
            bool raining = (map.weatherManager?.curWeather?.rainRate ?? 0f) > 0.25f;

            for (int i = 0; i < keysBuffer.Count; i++)
            {
                int idx = keysBuffer[i];
                ElementalCell ec = cells[idx];
                IntVec3 c = map.cellIndices.IndexToCell(idx);

                // Reactions inside the cell
                if (ec.fire > 0.02f && ec.frost > 0.02f)
                {
                    float melt = Math.Min(ec.fire, ec.frost) * 0.65f;
                    ec.fire -= melt;
                    ec.frost -= melt;
                    if (melt > 0.08f && !c.Fogged(map))
                        FleckMaker.ThrowDustPuff(c.ToVector3Shifted(), map, 0.6f);
                }
                if (ec.lightning > 0.25f && (ec.frost > 0.25f || (raining && !c.Roofed(map))))
                {
                    // Conduct keeps lightning lingering slightly longer in wet/icy cells
                    ec.lightning = Mathf.Clamp01(ec.lightning + 0.02f);
                }

                // Natural decay (faster with Gale unless cell is enclosed & matching)
                float galeBoost = 1f + ec.gale * 0.65f;
                ec.fire *= Mathf.Clamp01(1f - 0.06f * galeBoost);
                ec.frost *= Mathf.Clamp01(1f - 0.045f * galeBoost);
                ec.lightning *= Mathf.Clamp01(1f - 0.085f * galeBoost);
                ec.gale *= windy ? 0.96f : 0.86f;

                // Lightweight neighbor diffusion (East/West/North/South) gated by wall permeability
                if (deltaBuffer.Count < MaxActiveCells)
                {
                    float share = ec.gale > 0.15f ? 0.11f : 0.07f;
                    for (int d = 0; d < 4; d++)
                    {
                        IntVec3 n = c + GenAdj.CardinalDirections[d];
                        if (!n.InBounds(map)) continue;
                        if (n.Impassable(map) && !IsPermeableWall(n, aether)) continue;
                        float drift = (d == 1 && (windy || ec.gale > 0.25f)) ? share * 1.6f : share;
                        int nIdx = map.cellIndices.CellToIndex(n);
                        deltaBuffer.TryGetValue(nIdx, out var nd);
                        nd.fire += ec.fire * drift;
                        nd.frost += ec.frost * drift;
                        nd.lightning += ec.lightning * drift;
                        nd.gale += ec.gale * drift * 0.9f;
                        deltaBuffer[nIdx] = nd;
                    }
                    ec.Scale(1f - share * 3.1f);
                }

                if (ec.IsEmpty) removeBuffer.Add(idx);
                else cells[idx] = ec;
            }

            for (int i = 0; i < removeBuffer.Count; i++)
                cells.Remove(removeBuffer[i]);

            foreach (var kv in deltaBuffer)
            {
                if (!cells.TryGetValue(kv.Key, out var ec))
                {
                    if (cells.Count >= MaxActiveCells) continue;
                    ec = default;
                }
                ec.fire = Mathf.Clamp01(ec.fire + kv.Value.fire);
                ec.frost = Mathf.Clamp01(ec.frost + kv.Value.frost);
                ec.lightning = Mathf.Clamp01(ec.lightning + kv.Value.lightning);
                ec.gale = Mathf.Clamp01(ec.gale + kv.Value.gale);
                if (!ec.IsEmpty) cells[kv.Key] = ec;
            }
            cellCountCache = cells.Count;
        }

        private bool IsPermeableWall(IntVec3 c, MapComponent_AetherFlow aether)
        {
            Building edifice = c.GetEdifice(map);
            if (edifice == null) return true;
            if (MapComponent_AetherFlow.IsPermeableEmbrasure(edifice.def)) return true;
            return MapComponent_AetherFlow.EvaluateMaterialPermeability(edifice.Stuff ?? edifice.def, edifice is Building_Door) >= 0.20f;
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
            keysBuffer.Clear();
            keysBuffer.AddRange(cells.Keys);
            int checkedItems = 0;
            for (int i = 0; i < keysBuffer.Count && checkedItems < 120; i++)
            {
                ElementalCell ec = cells[keysBuffer[i]];
                if (ec.frost < 0.35f) continue;
                IntVec3 c = map.cellIndices.IndexToCell(keysBuffer[i]);
                var things = c.GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    if (things[j] is ThingWithComps twc)
                    {
                        CompRottable rot = twc.GetComp<CompRottable>();
                        if (rot != null && rot.Stage == RotStage.Fresh && rot.RotProgress > 0f)
                        {
                            float reduction = Mathf.Min(rot.RotProgress, PawnAndFoodIntervalTicks * 0.40f * ec.frost);
                            rot.RotProgress -= reduction;
                            checkedItems++;
                        }
                    }
                }
            }
        }

        private static readonly Dictionary<int, Material> OverlayMaterialCache = new Dictionary<int, Material>();

        private static Material GetOverlayMaterial(ElementalKind dom, float alpha)
        {
            int bucket = Mathf.Clamp(Mathf.RoundToInt(alpha * 25f), 1, 25);
            int key = ((int)dom << 8) | bucket;
            if (!OverlayMaterialCache.TryGetValue(key, out Material mat) || mat == null)
            {
                Color col = ElementalAetherUtility.ColorFor(dom);
                col.a = bucket / 25f;
                mat = SolidColorMaterials.SimpleSolidColorMaterial(col);
                OverlayMaterialCache[key] = mat;
            }
            return mat;
        }

        public override void MapComponentUpdate()
        {
            if (!ShouldDrawOverlay || Find.CurrentMap != map || cells.Count == 0) return;
            float maxAlpha = ElementalAetherSettings.Instance?.overlayOpacity ?? 0.55f;
            foreach (var kv in cells)
            {
                ElementalKind dom = kv.Value.Dominant(out float strength);
                if (dom == ElementalKind.None || strength < 0.06f) continue;
                IntVec3 c = map.cellIndices.IndexToCell(kv.Key);
                if (!c.InBounds(map) || c.Fogged(map)) continue;
                float alpha = Mathf.Clamp(strength * maxAlpha, 0.08f, maxAlpha);
                Material mat = GetOverlayMaterial(dom, alpha);
                Vector3 pos = c.ToVector3ShiftedWithAltitude(AltitudeLayer.MoteOverheadLow);
                GenDraw.DrawMeshNowOrLater(MeshPool.plane10, pos, Quaternion.identity, mat, false);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                scribeKeys = new List<int>(cells.Count);
                scribeFire = new List<float>(cells.Count);
                scribeFrost = new List<float>(cells.Count);
                scribeLightning = new List<float>(cells.Count);
                scribeGale = new List<float>(cells.Count);
                foreach (var kv in cells)
                {
                    scribeKeys.Add(kv.Key);
                    scribeFire.Add(kv.Value.fire);
                    scribeFrost.Add(kv.Value.frost);
                    scribeLightning.Add(kv.Value.lightning);
                    scribeGale.Add(kv.Value.gale);
                }
                scribePureOnly = new List<string>(pureOnlyCrystallizers);
            }

            Scribe_Collections.Look(ref scribeKeys, "TM_EA_keys", LookMode.Value);
            Scribe_Collections.Look(ref scribeFire, "TM_EA_fire", LookMode.Value);
            Scribe_Collections.Look(ref scribeFrost, "TM_EA_frost", LookMode.Value);
            Scribe_Collections.Look(ref scribeLightning, "TM_EA_lightning", LookMode.Value);
            Scribe_Collections.Look(ref scribeGale, "TM_EA_gale", LookMode.Value);
            Scribe_Collections.Look(ref scribePureOnly, "TM_EA_pureOnlyCryst", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                cells ??= new Dictionary<int, ElementalCell>();
                cells.Clear();
                if (scribeKeys != null && scribeFire != null && scribeFrost != null && scribeLightning != null && scribeGale != null)
                {
                    int n = Math.Min(scribeKeys.Count, Math.Min(scribeFire.Count, Math.Min(scribeFrost.Count, Math.Min(scribeLightning.Count, scribeGale.Count))));
                    for (int i = 0; i < n; i++)
                    {
                        var ec = new ElementalCell
                        {
                            fire = scribeFire[i],
                            frost = scribeFrost[i],
                            lightning = scribeLightning[i],
                            gale = scribeGale[i]
                        };
                        if (!ec.IsEmpty) cells[scribeKeys[i]] = ec;
                    }
                }
                pureOnlyCrystallizers = scribePureOnly != null ? new HashSet<string>(scribePureOnly) : new HashSet<string>();
                cellCountCache = cells.Count;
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
            Log.Message("[RWoM: Elemental Aether] Initialized (4 elements, original Aether Crystallizer integration, Lightning Rod, Frost/Gale spell items).");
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

    [HarmonyPatch(typeof(CompAetherCrystallizer), "SpawnCondensedCrystal")]
    internal static class Patch_AetherCrystallizer_SpawnCrystal
    {
        private static readonly FieldInfo TotalProducedField =
            AccessTools.Field(typeof(CompAetherCrystallizer), "totalCrystalsProduced");
        private static readonly FieldInfo LastProducedField =
            AccessTools.Field(typeof(CompAetherCrystallizer), "lastProducedCrystalDefName");

        private static bool Prefix(CompAetherCrystallizer __instance, int impuritySlot)
        {
            // Only infuse Pure Mana batches; never hijack Necrotic/Wild/Anima/Void impurity crystallization.
            if (impuritySlot >= 0 || __instance?.parent?.Map == null) return true;
            if (!(ElementalAetherSettings.Instance?.infuseCrystallizer ?? true)) return true;
            var ea = MapComponent_ElementalAether.For(__instance.parent.Map);
            if (ea == null || ea.IsPureOnly(__instance.parent)) return true;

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

    [HarmonyPatch(typeof(CompAetherCrystallizer), nameof(CompAetherCrystallizer.CompGetGizmosExtra))]
    internal static class Patch_AetherCrystallizer_Gizmos
    {
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> values, CompAetherCrystallizer __instance)
        {
            foreach (Gizmo g in values)
                yield return g;

            var ea = MapComponent_ElementalAether.For(__instance?.parent?.Map);
            if (ea == null) yield break;
            bool pureOnly = ea.IsPureOnly(__instance.parent);
            yield return new Command_Action
            {
                defaultLabel = (pureOnly ? "TM_EA_CrystPureOnly" : "TM_EA_CrystInfuseOn").Translate(),
                defaultDesc = "TM_EA_CrystInfuseDesc".Translate(),
                icon = ElementalAetherUtility.OverlayIcon,
                action = () => ea.TogglePureOnly(__instance.parent)
            };
        }
    }

    [HarmonyPatch(typeof(CompAetherCrystallizer), nameof(CompAetherCrystallizer.CompInspectStringExtra))]
    internal static class Patch_AetherCrystallizer_Inspect
    {
        private static void Postfix(CompAetherCrystallizer __instance, ref string __result)
        {
            var ea = MapComponent_ElementalAether.For(__instance?.parent?.Map);
            if (ea == null) return;
            ElementalKind dom = ea.SampleDominantForThing(__instance.parent, out float strength);
            if (dom == ElementalKind.None || strength < 0.05f) return;
            string line;
            if (ea.IsPureOnly(__instance.parent))
                line = "TM_EA_CrystInspectPureOnly".Translate(ElementalAetherUtility.Label(dom), Mathf.RoundToInt(strength * 100f));
            else if (strength >= ElementalAetherUtility.InfuseThreshold)
                line = "TM_EA_CrystInspectReady".Translate(ElementalAetherUtility.Label(dom), Mathf.RoundToInt(strength * 100f));
            else
                line = "TM_EA_CrystInspectLow".Translate(ElementalAetherUtility.Label(dom), Mathf.RoundToInt(strength * 100f));
            __result = string.IsNullOrEmpty(__result) ? line : __result + "\n" + line;
        }
    }

    [HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
    internal static class Patch_PlaySettings_ElementalOverlay
    {
        private static void Postfix(WidgetRow row, bool worldView)
        {
            if (worldView || row == null) return;
            row.ToggleableIcon(
                ref MapComponent_ElementalAether.ShowOverlay,
                ElementalAetherUtility.OverlayIcon,
                "TM_EA_OverlayTooltip".Translate(),
                SoundDefOf.Mouseover_ButtonToggle);
        }
    }

    [HarmonyPatch(typeof(AetherOverlayUI), "DrawHoveredCellReadout")]
    internal static class Patch_AetherOverlayUI_ElementalReadout
    {
        private static void Postfix(IntVec3 cell)
        {
            Map map = Find.CurrentMap;
            if (map == null || !cell.InBounds(map) || cell.Fogged(map)) return;
            var ea = MapComponent_ElementalAether.For(map);
            if (ea == null) return;
            var ec = ea.GetCell(cell);
            if (ec.IsEmpty) return;

            var parts = new List<string>(4);
            if (ec.fire >= 0.03f) parts.Add($"{ElementalAetherUtility.Label(ElementalKind.Fire)}: {Mathf.RoundToInt(ec.fire * 100)}%");
            if (ec.frost >= 0.03f) parts.Add($"{ElementalAetherUtility.Label(ElementalKind.Frost)}: {Mathf.RoundToInt(ec.frost * 100)}%");
            if (ec.lightning >= 0.03f) parts.Add($"{ElementalAetherUtility.Label(ElementalKind.Lightning)}: {Mathf.RoundToInt(ec.lightning * 100)}%");
            if (ec.gale >= 0.03f) parts.Add($"{ElementalAetherUtility.Label(ElementalKind.Gale)}: {Mathf.RoundToInt(ec.gale * 100)}%");
            if (parts.Count == 0) return;

            ElementalKind dom = ec.Dominant(out _);
            string text = string.Join(" · ", parts);
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            float boxW = Text.CalcSize(text).x + 18f;
            float boxH = 22f;
            Vector2 mouse = Event.current.mousePosition;
            float bx = Mathf.Min(mouse.x + 18f, UI.screenWidth - boxW - 8f);
            float by = Mathf.Min(UI.screenHeight - boxH - 8f, mouse.y + 4f);
            Rect box = new Rect(bx, by, boxW, boxH);
            Color col = ElementalAetherUtility.ColorFor(dom);
            Widgets.DrawBoxSolidWithOutline(box, new Color(0.07f, 0.10f, 0.14f, 0.90f), col);
            GUI.color = Color.Lerp(col, Color.white, 0.35f);
            Widgets.Label(new Rect(box.x + 8f, box.y + 2f, box.width - 14f, 18f), text);
            GUI.color = Color.white;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }
    }

    [HarmonyPatch(typeof(MouseoverReadout), nameof(MouseoverReadout.MouseoverReadoutOnGUI))]
    internal static class Patch_MouseoverReadout_ElementalAether
    {
        private static void Postfix()
        {
            if (!MapComponent_ElementalAether.ShowOverlay || MapComponent_AetherFlow.ShowManaFlowOverlay || Event.current.type != EventType.Repaint) return;
            Map map = Find.CurrentMap;
            if (map == null) return;
            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map) || cell.Fogged(map)) return;
            var ea = MapComponent_ElementalAether.For(map);
            if (ea == null) return;
            var ec = ea.GetCell(cell);
            if (ec.IsEmpty) return;

            string text = $"[EA] {ElementalAetherUtility.Label(ElementalKind.Fire)}:{Mathf.RoundToInt(ec.fire * 100)}%  "
                + $"{ElementalAetherUtility.Label(ElementalKind.Frost)}:{Mathf.RoundToInt(ec.frost * 100)}%  "
                + $"{ElementalAetherUtility.Label(ElementalKind.Lightning)}:{Mathf.RoundToInt(ec.lightning * 100)}%  "
                + $"{ElementalAetherUtility.Label(ElementalKind.Gale)}:{Mathf.RoundToInt(ec.gale * 100)}%";
            Rect rect = new Rect(15f, UI.screenHeight - 98f, 440f, 22f);
            Widgets.Label(rect, text);
        }
    }
}
