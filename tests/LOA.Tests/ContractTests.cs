using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Writes spawn and contract content to a temp pack and loads it.</summary>
    internal sealed class ContractPack : IDisposable
    {
        public const string Raiders = "<Spawn id=\"a:raiders\" behaviour=\"patrol\" template=\"looters_template\" strength=\"0.5\" min=\"5\" max=\"40\" lifetime=\"3\" tracked=\"true\" name=\"{=a_r}Raiders\"/>";

        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_contract_tests_" + Guid.NewGuid().ToString("N"));

        /// <summary>Loads a contracts.xml whose body starts on line 3, with <see cref="Raiders"/> as the only spawn.</summary>
        public ContentSet Load(string body, string spawns = Raiders, string? events = null)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "spawns.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Spawns>\n" + spawns + "\n</Spawns>");
            File.WriteAllText(Path.Combine(source.Directory, "contracts.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Contracts>\n" + body + "\n</Contracts>");
            if (events != null)
            {
                File.WriteAllText(Path.Combine(source.Directory, "events.xml"), "<Events>" + events + "</Events>");
            }

            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { source });
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>Towns, their notables and villages, and what the contracts did to the player.</summary>
    internal sealed class FakeContractWorld : IContractWorld, IContractVillageRaids, IContractCultureRoutes, IContractFieldTargets, IContractTournaments, IContractVentures, IContractQuietWork
    {
        // Quiet work: armies to shadow, disguise contacts and town houses. Everything is off until a test turns it on.
        public Dictionary<string, List<string>> Armies { get; } = new Dictionary<string, List<string>>();
        public HashSet<string> Shadowed { get; } = new HashSet<string>();
        public bool Disguise { get; set; }
        public HashSet<string> Contacts { get; } = new HashSet<string>();
        public int FreeHouses { get; set; }
        public List<(string Town, string House)> ReservedHouses { get; } = new List<(string, string)>();
        public IReadOnlyList<string> ArmyLeaders(string townId) => Armies.TryGetValue(townId, out var a) ? a : new List<string>();
        public bool IsArmyLeader(string townId, string heroId) => ArmyLeaders(townId).Contains(heroId);
        public bool PlayerShadows(string heroId) => Shadowed.Contains(heroId);
        public bool DisguiseAvailable => Disguise;
        public bool ContactSet(string townId) => Contacts.Contains(townId);
        public bool HouseFree(string townId) => FreeHouses > 0;
        public string? ReserveHouse(string townId, string giverId)
        {
            if (FreeHouses <= 0)
            {
                return null;
            }

            FreeHouses--;
            var house = "house_" + (ReservedHouses.Count + 1);
            ReservedHouses.Add((townId, house));
            return house;
        }

        public void ReleaseHouse(string townId, string houseId)
        {
            if (ReservedHouses.Remove((townId, houseId)))
            {
                FreeHouses++;
            }
        }

        public bool Forged { get; set; }
        public bool Alley { get; set; }
        public bool HasForgedWeapon(string kind, int minTier) => Forged;
        public bool TakeForgedWeapon(string kind, int minTier)
        {
            var had = Forged;
            Forged = false;
            return had;
        }

        public bool AlleyForTaking(string townId) => Alley;

        public HashSet<string> Tournaments { get; } = new HashSet<string>();
        public bool HasTournament(string townId) => Tournaments.Contains(townId);

        public bool VillaTutorialAvailable { get; set; }
        public bool NavalContractsAvailable { get; set; }
        public bool HasBoat { get; set; }
        public List<string> Pirates { get; } = new List<string>();
        public List<(string Keep, string Prisoner)> Captives { get; } = new List<(string, string)>();

        public string? PirateNear(string townId, IReadOnlyCollection<string> excluded) =>
            NavalContractsAvailable ? Pirates.FirstOrDefault(p => !excluded.Contains(p)) : null;
        public bool CanHuntPirate(string partyId) => NavalContractsAvailable && Pirates.Contains(partyId);
        public List<string> BountyParties { get; } = new List<string>();
        public string? BountyPartyNear(string townId, int tier, IReadOnlyCollection<string> excluded) => BountyParties.FirstOrDefault(p => !excluded.Contains(p));
        public bool CanHuntParty(string partyId) => BountyParties.Contains(partyId);
        public IReadOnlyList<(string Keep, string Prisoner)> CaptivesNear(string originId) => Captives;
        public bool CaptiveHeld(string keepId, string prisonerId) => Captives.Contains((keepId, prisonerId));

        public Dictionary<string, string> Cultures { get; } = new Dictionary<string, string>();
        public string? PlayerSettlementId { get; set; }
        public string? TownCulture(string townId) => Cultures.TryGetValue(townId, out var culture) ? culture : null;
        public List<(string Village, bool? Looted)> RaidChanges { get; } = new List<(string, bool?)>();

        public Dictionary<string, int> Defenders { get; } = new Dictionary<string, int>();
        public int VillageDefenders(string villageId) => Defenders.TryGetValue(villageId, out var men) ? men : 0;

        public bool BeginRaid(string villageId, string partyId)
        {
            RaidChanges.Add((villageId, null));
            return true;
        }

        public void EndRaid(string villageId, string? partyId, bool looted) => RaidChanges.Add((villageId, looted));

        public Dictionary<string, List<string>> Notables { get; } = new Dictionary<string, List<string>>
        {
            ["town_a"] = new List<string> { "notable_1", "notable_2", "notable_3", "notable_4" },
        };

        public Dictionary<string, List<string>> Villages { get; } = new Dictionary<string, List<string>>
        {
            ["town_a"] = new List<string> { "village_1", "village_2" },
        };

        public HashSet<string> Dead { get; } = new HashSet<string>();

        public Dictionary<string, int> Relations { get; } = new Dictionary<string, int>();

        public Dictionary<string, MapPoint> Positions { get; } = new Dictionary<string, MapPoint>
        {
            ["town_a"] = new MapPoint(0, 0),
            ["village_1"] = new MapPoint(50, 50),
            ["village_2"] = new MapPoint(-50, 50),
        };

        public float Renown { get; set; }

        public int Gold { get; private set; }

        public bool IsTown(string settlementId) => Notables.ContainsKey(settlementId);

        public IReadOnlyList<string> TownNotables(string townId) => Notables.TryGetValue(townId, out var n) ? n : new List<string>();

        public Dictionary<string, List<string>> Castles { get; } = new Dictionary<string, List<string>>();
        public IReadOnlyList<string> TownCastles(string townId) => Castles.TryGetValue(townId, out var c) ? c : Array.Empty<string>();

        public IReadOnlyList<string> TownVillages(string townId) => Villages.TryGetValue(townId, out var v) ? v : new List<string>();

        public bool HeroAlive(string heroId) =>
            !Dead.Contains(heroId) && (Notables.Values.Any(n => n.Contains(heroId)) || Lords.ContainsValue(heroId) || Recipients.Contains(heroId)
                || HomeLords.Values.Any(l => l.Contains(heroId)) || ClanLords.Values.Any(l => l.Contains(heroId)));

        /// <summary>Lords who can take a missive (C10), with their places in <see cref="HeroPositions"/>.</summary>
        public List<string> Recipients { get; } = new List<string>();

        public Dictionary<string, MapPoint> HeroPositions { get; } = new Dictionary<string, MapPoint>();

        public Dictionary<string, MapPoint> PartyPositions { get; } = new Dictionary<string, MapPoint>();

        public HashSet<string> Hostile { get; } = new HashSet<string>();

        public MapPoint? PlayerPos { get; set; } = new MapPoint(0, 0);

        public MapPoint? PlayerPosition => PlayerPos;

        public MapPoint? PartyPosition(string partyId) => PartyPositions.TryGetValue(partyId, out var p) ? p : (MapPoint?)null;

        public MapPoint? HeroPosition(string heroId) => HeroPositions.TryGetValue(heroId, out var p) ? p : (MapPoint?)null;

        public string? NearestSettlement(MapPoint point) =>
            Positions.Count == 0 ? null : Positions.OrderBy(p => p.Value.DistanceTo(point)).First().Key;

        public bool HostileToPlayer(string settlementId) => Hostile.Contains(settlementId);

        public HashSet<(string From, string To)> BlockedRoutes { get; } = new HashSet<(string, string)>();

        public float? LandRouteDistance(string fromTownId, string toTownId) =>
            !BlockedRoutes.Contains((fromTownId, toTownId)) && Positions.TryGetValue(fromTownId, out var from)
                && Positions.TryGetValue(toTownId, out var to) ? from.DistanceTo(to) : (float?)null;

        public IReadOnlyList<string> MissiveRecipients() => Recipients;

        public List<string> Hideouts { get; } = new List<string>();

        public List<string> Revealed { get; } = new List<string>();

        public IReadOnlyList<string> InfestedHideouts() => Hideouts;

        public bool HideoutInfested(string hideoutId) => Hideouts.Contains(hideoutId);

        public void RevealHideout(string hideoutId) => Revealed.Add(hideoutId);

        /// <summary>Kingdoms at war with each town's faction.</summary>
        public Dictionary<string, List<string>> Enemies { get; } = new Dictionary<string, List<string>>();

        public IReadOnlyList<string> TownEnemies(string townId) => Enemies.TryGetValue(townId, out var e) ? e : new List<string>();

        public bool AtWar(string townId, string factionId) => TownEnemies(townId).Contains(factionId);

        public bool PlayerInKingdom { get; set; }

        public HashSet<string> PlayerWars { get; } = new HashSet<string>();

        public bool PlayerAtWarWith(string factionId) => PlayerWars.Contains(factionId);

        public void DeclarePlayerWar(string factionId) => PlayerWars.Add(factionId);

        public void MakePlayerPeace(string factionId) => PlayerWars.Remove(factionId);

        /// <summary>Other towns of each town's faction.</summary>
        public Dictionary<string, List<string>> Kin { get; } = new Dictionary<string, List<string>>();

        public IReadOnlyList<string> FactionTowns(string townId) => Kin.TryGetValue(townId, out var k) ? k : new List<string>();

        public bool CanMakeVip { get; set; } = true;

        public HashSet<string> Vips { get; } = new HashSet<string>();

        public List<string> RemovedVips { get; } = new List<string>();

        private int _vips;

        public string? CreateVip(string townId)
        {
            if (!CanMakeVip)
            {
                return null;
            }

            var id = "vip_" + ++_vips;
            Vips.Add(id);
            return id;
        }

        public bool VipWithPlayer(string heroId) => Vips.Contains(heroId);

        public void RemoveVip(string heroId)
        {
            Vips.Remove(heroId);
            RemovedVips.Add(heroId);
        }

        /// <summary>Each town's lord, if it has one the player can work for.</summary>
        public Dictionary<string, string> Lords { get; } = new Dictionary<string, string>();

        public Dictionary<string, float> Power { get; } = new Dictionary<string, float>();

        public Dictionary<string, int> ClanGolds { get; } = new Dictionary<string, int>();

        public HashSet<string> KnownItems { get; } = new HashSet<string> { "grain" };

        public Dictionary<string, int> Items { get; } = new Dictionary<string, int>();

        public IReadOnlyList<string> AllTowns() => Notables.Keys.ToList();

        public string? TownLord(string townId) => Lords.TryGetValue(townId, out var lord) ? lord : null;

        public Dictionary<string, List<string>> HomeLords { get; } = new Dictionary<string, List<string>>();

        public IReadOnlyList<string> TownHomeLords(string townId) => HomeLords.TryGetValue(townId, out var lords) ? lords : new List<string>();

        public Dictionary<string, List<string>> ClanLords { get; } = new Dictionary<string, List<string>>();

        public IReadOnlyList<string> TownOwnerClanLords(string townId) => ClanLords.TryGetValue(townId, out var lords) ? lords : new List<string>();

        public bool IsLord(string heroId) => Lords.ContainsValue(heroId) || Recipients.Contains(heroId);

        public float HeroPower(string heroId) => Power.TryGetValue(heroId, out var p) ? p : 100;

        public HashSet<string> Criminals { get; } = new HashSet<string>();

        public bool IsCriminal(string heroId) => Criminals.Contains(heroId);

        public List<(string Town, float Crime)> CrimeChanges { get; } = new List<(string, float)>();

        public bool AddCrimeAtTown(string townId, float amount)
        {
            CrimeChanges.Add((townId, amount));
            return true;
        }

        public int ClanGold(string heroId) => ClanGolds.TryGetValue(heroId, out var g) ? g : 10000;

        public bool ItemExists(string itemId) => KnownItems.Contains(itemId);

        public int PlayerItemCount(string itemId) => Items.TryGetValue(itemId, out var n) ? n : 0;

        public bool GivePlayerItems(string itemId, int amount)
        {
            Items[itemId] = PlayerItemCount(itemId) + amount;
            return true;
        }

        public bool TakePlayerItems(string itemId, int amount)
        {
            if (PlayerItemCount(itemId) < amount)
            {
                return false;
            }

            Items[itemId] -= amount;
            return true;
        }

        public int RelationWithPlayer(string heroId) => Relations.TryGetValue(heroId, out var r) ? r : 0;

        public void ChangeRelationWithPlayer(string heroId, int change) => Relations[heroId] = RelationWithPlayer(heroId) + change;

        public float PlayerRenown => Renown;

        public int PlayerPartySize { get; set; } = 20;

        public void GivePlayerGold(int amount) => Gold += amount;

        public void GivePlayerRenown(int amount) => Renown += Math.Max(0, amount);

        public MapPoint? SettlementPosition(string settlementId) => Positions.TryGetValue(settlementId, out var p) ? p : (MapPoint?)null;
    }

    /// <summary>A quest log that records what it was told.</summary>
    internal sealed class FakeContractJournal : IContractJournal
    {
        public HashSet<string> Open { get; } = new HashSet<string>();

        public List<string> Calls { get; } = new List<string>();

        void IContractJournal.Open(ActiveContract contract, ContractTemplate? template)
        {
            Open.Add(contract.Id);
            Calls.Add("open:" + contract.Id);
        }

        public void Progress(ActiveContract contract) => Calls.Add($"progress:{contract.Id}:{contract.Defeated}");

        public List<MapDirection?> SightedDirections { get; } = new List<MapDirection?>();

        public void Sighted(ActiveContract contract, string settlementId, MapDirection? direction)
        {
            Calls.Add($"sighted:{contract.Id}:{settlementId}");
            SightedDirections.Add(direction);
        }

        public string Title(ActiveContract contract) => "{=!}Title of " + contract.Id;

        public void Close(ActiveContract contract, ContractOutcome outcome)
        {
            Open.Remove(contract.Id);
            Calls.Add($"close:{contract.Id}:{outcome}");
        }

        public IReadOnlyList<string> OpenIds() => Open.ToList();

        public void CloseOrphan(string contractId)
        {
            Open.Remove(contractId);
            Calls.Add("orphan:" + contractId);
        }
    }

    public class ContractDefinitionTests : IDisposable
    {
        private readonly ContractPack _pack = new ContractPack();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void AContractLoadsWithItsTiersAndDefaults()
        {
            var set = _pack.Load("<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" purposes=\"loa:mercenary\" title=\"{=a_t}Clear {VILLAGE}\" description=\"{=a_d}Go\">\n"
                + "  <Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-5\" parties=\"2\"/>\n"
                + "  <Tier level=\"2\" renown=\"100\" gold=\"900\" parties=\"2-3\"/>\n"
                + "</Contract>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var contract = set.Contracts.Find("a:clear")!;
            Assert.Equal(ContractType.BeatParties, contract.Type);
            Assert.Equal("a:raiders", contract.SpawnId);
            Assert.Equal(ContractTemplate.DefaultWeight, contract.Weight);
            Assert.Equal(ContractTemplate.DefaultDays, contract.Days);
            Assert.Contains("loa:mercenary", contract.Purposes);
            Assert.Equal(2, contract.Tiers.Count);
            var two = contract.Tier(2)!;
            Assert.Equal(100, two.Renown);
            Assert.Equal(2, two.MinParties);
            Assert.Equal(3, two.MaxParties);
            Assert.Equal(0, two.Prestige);
            Assert.Equal(-5, contract.Tier(1)!.FailRelation);
        }

        [Fact]
        public void BadContractsAreSkippedWithTheirFileAndLine()
        {
            var set = _pack.Load("<Contract id=\"a:no_type\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:bad_type\" type=\"escort\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:no_tiers\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"/>\n"
                + "<Contract id=\"a:bad_parties\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"3-2\"/></Contract>\n"
                + "<Contract id=\"a:too_many\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"9\"/></Contract>\n"
                + "<Contract id=\"a:bad_fail\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" failRelation=\"5\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"Bad Id\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            Assert.Empty(set.Contracts.Entries);
            Assert.True(set.ErrorCount >= 7, string.Join(Environment.NewLine, set.Issues));
            Assert.All(set.Issues.Where(i => !i.IsWarning), i => Assert.EndsWith("contracts.xml", i.File));
            Assert.Contains(set.Issues, i => i.Line == 3);
            Assert.Contains(set.Issues, i => i.Line == 9);
        }

        [Fact]
        public void ADeliveryAndItsPostAndEffectsLoad()
        {
            var set = _pack.Load("<Contract id=\"a:grain\" type=\"deliver\" item=\"item:grain\" target=\"town\" givers=\"notable lord\" title=\"{=a_t}T\" description=\"{=a_d}D\" outcome=\"{=a_o}O\">\n"
                + "  <Post chance=\"0.25\"><Condition type=\"settlement_stat\" stat=\"food\" below=\"40\"/></Post>\n"
                + "  <Tier level=\"1\" gold=\"100\" amount=\"20\"/>\n"
                + "  <OnSuccess><Effect type=\"change_settlement\" stat=\"food\" value=\"40\"/></OnSuccess>\n"
                + "  <OnFail><Effect type=\"change_settlement\" stat=\"loyalty\" value=\"-3\"/></OnFail>\n"
                + "</Contract>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var contract = set.Contracts.Find("a:grain")!;
            Assert.Equal(ContractType.Deliver, contract.Type);
            Assert.Equal("grain", contract.ItemId);
            Assert.Equal(ContractTarget.Town, contract.Target);
            Assert.Equal(ContractGivers.Notable | ContractGivers.Lord, contract.Givers);
            Assert.Equal(0.25f, contract.PostChance, 3);
            Assert.NotNull(contract.PostCondition);
            Assert.Equal(20, contract.Tier(1)!.Amount);
            Assert.Single(contract.OnSuccess);
            Assert.Single(contract.OnFail);
            Assert.Equal("{=a_o}O", contract.Outcome);
        }

        [Fact]
        public void TheDefaultsAreNotablesAVillageAndARareChance()
        {
            var set = _pack.Load("<Contract id=\"a:clear\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            var contract = set.Contracts.Find("a:clear")!;
            Assert.Equal(ContractGivers.Notable, contract.Givers);
            Assert.Equal(ContractTarget.Village, contract.Target);
            Assert.Equal(ContractTemplate.DefaultPostChance, contract.PostChance);
            Assert.Null(contract.PostCondition);
            Assert.Empty(contract.OnSuccess);
        }

        [Theory]
        [InlineData("type=\"deliver\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/>")]
        [InlineData("type=\"deliver\" item=\"item:grain\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"deliver\" item=\"item:grain\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/>")]
        [InlineData("type=\"deliver\" item=\"grain\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/>")]
        [InlineData("type=\"beat_parties\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" givers=\"king\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" target=\"castle\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Post/><Post/><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Post chance=\"2\"/><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" icon=\"General/Icons/Food\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" icon=\"General Icons\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        public void BadC08ContractsAreSkipped(string rest)
        {
            var set = _pack.Load("<Contract id=\"a:bad\" " + rest + "</Contract>");

            Assert.Null(set.Contracts.Find("a:bad"));
            Assert.True(set.ErrorCount >= 1, string.Join(Environment.NewLine, set.Issues));
        }

        [Fact]
        public void ContentTextHasNoMisreadCharacters()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "LOA.sln")))
            {
                root = root.Parent;
            }

            // UTF-8 punctuation read as Windows-1252 starts with one of these.
            var bad = Directory.EnumerateFiles(Path.Combine(root!.FullName, "src", "LOA.Content", "ModuleData"), "*.xml", SearchOption.AllDirectories)
                .Where(file => File.ReadAllText(file) is var text && (text.Contains("\u00C3") || text.Contains("\u00E2\u20AC") || text.Contains("\uFFFD")))
                .ToList();
            Assert.Empty(bad);
        }

        [Fact]
        public void AContractsMapIconLoadsAndFallsBackToItsTypesIcon()
        {
            var set = _pack.Load(
                "<Contract id=\"a:food\" type=\"deliver\" item=\"item:grain\" icon=\"General\\Icons\\Food\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/></Contract>"
                + "<Contract id=\"a:coin\" type=\"deliver\" item=\"item:grain\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/></Contract>"
                + "<Contract id=\"a:fight\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal("General\\Icons\\Food", set.Contracts.Find("a:food")!.MapIcon);
            Assert.Null(set.Contracts.Find("a:coin")!.Icon);
            Assert.Equal(ContractTemplate.DefaultIcon(ContractType.Deliver), set.Contracts.Find("a:coin")!.MapIcon);
            Assert.Equal(ContractTemplate.DefaultIcon(ContractType.BeatParties), set.Contracts.Find("a:fight")!.MapIcon);
            Assert.NotEqual(ContractTemplate.DefaultIcon(ContractType.Deliver), ContractTemplate.DefaultIcon(ContractType.BeatParties));
        }

        [Fact]
        public void AContractsMapArtLoadsAndFallsBackToItsTypesArt()
        {
            var set = _pack.Load(
                "<Contract id=\"a:food\" type=\"deliver\" item=\"item:grain\" art=\"APack/Art/grain\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/></Contract>"
                + "<Contract id=\"a:ride\" type=\"escort\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/><Tier level=\"3\" gold=\"1\"/></Contract>"
                + "<Contract id=\"a:bad\" type=\"missive\" art=\"../x.png\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/></Contract>");

            Assert.Equal("APack/Art/grain", set.Contracts.Find("a:food")!.MapArt);
            Assert.Equal(ContractTemplate.DefaultArt(ContractType.Escort), set.Contracts.Find("a:ride")!.MapArt);
            Assert.Equal(3, set.Contracts.Find("a:ride")!.TopTier);
            var bad = set.Contracts.Find("a:bad")!;
            Assert.Null(bad.Art);
            Assert.Equal(ContractTemplate.DefaultArt(ContractType.Missive), bad.MapArt);
            Assert.Contains(set.Issues, i => i.Message.Contains("art=\"../x.png\""));
            Assert.Equal(4, new[] { ContractType.BeatParties, ContractType.Deliver, ContractType.Escort, ContractType.Missive }
                .Select(ContractTemplate.DefaultArt).Distinct().Count());
        }

        [Fact]
        public void EveryShippedContractsMapArtIsAFileInTheModule()
        {
            var root = Path.Combine(ShippedContent.LoaPack, "..", "..", "..", "LOA.Core", "_Module");
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            var contracts = set.Contracts.Entries.Select(e => e.Value).ToList();
            Assert.NotEmpty(contracts);
            foreach (var template in contracts)
            {
                var art = template.MapArt;
                Assert.StartsWith("LOA/", art);
                var file = Path.Combine(root, art.Substring(4).Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.True(File.Exists(file), $"{template.Id}: {file} is missing");
            }

            Assert.True(File.Exists(Path.Combine(root, "LoaArt", "contracts", "star.png")));
            Assert.True(File.Exists(Path.Combine(root, "LoaArt", "contracts", "badge.png")));
            Assert.True(File.Exists(Path.Combine(root, "LoaArt", "contracts", "badge_hover.png")));
            Assert.True(File.Exists(Path.Combine(root, "LoaArt", "contracts", "tail.png")));
        }

        [Fact]
        public void TheMapShowsOneIconPerTownWithWork()
        {
            var set = _pack.Load(
                "<Contract id=\"a:food\" type=\"deliver\" item=\"item:grain\" icon=\"General\\Icons\\Food\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"5\"/></Contract>"
                + "<Contract id=\"a:fight\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");
            var offers = new[]
            {
                new ContractOffer("o1", "town_b", "a:fight", 1, "n1", "v1", 2, 0),
                new ContractOffer("o2", "town_a", "a:food", 1, "n2", "town_a", 5, 0),
                new ContractOffer("o3", "town_b", "a:food", 1, "n3", "town_b", 5, 0),
                new ContractOffer("o4", "town_c", "a:gone", 1, "n4", "v4", 2, 0),
            };

            var markers = ContractMapMarkers.Build(offers, set.Contracts.Find);

            Assert.Equal(new[] { "town_a", "town_b" }, markers.Select(m => m.TownId));
            Assert.Equal("General\\Icons\\Food", markers[0].Sprite);
            Assert.Equal("o1", markers[1].OfferId);
            Assert.Equal(ContractTemplate.DefaultIcon(ContractType.BeatParties), markers[1].Sprite);
            Assert.Equal(ContractTemplate.DefaultArt(ContractType.Deliver), markers[0].Art);
            Assert.Equal(1, markers[1].Tier);
            Assert.Equal(1, markers[0].Count);
            Assert.Equal(2, markers[1].Count);
            Assert.Empty(ContractMapMarkers.Build(Array.Empty<ContractOffer>(), set.Contracts.Find));
        }

        [Fact]
        public void TheIconsRebuildOnlyWhenTheOffersChange()
        {
            var a = new ContractMarker("town_a", "o1", "a:x", "S1");
            var b = new ContractMarker("town_b", "o2", "a:y", "S2");
            var none = Array.Empty<ContractMarker>();

            Assert.False(ContractMapMarkers.Changed(new[] { a, b }, new[] { new ContractMarker("town_a", "o1", "a:x", "S1"), b }));
            Assert.False(ContractMapMarkers.Changed(none, none));
            Assert.True(ContractMapMarkers.Changed(none, new[] { a }));
            Assert.True(ContractMapMarkers.Changed(new[] { a, b }, new[] { a }));
            Assert.True(ContractMapMarkers.Changed(new[] { a }, new[] { new ContractMarker("town_a", "o9", "a:x", "S1") }));
            Assert.True(ContractMapMarkers.Changed(new[] { a }, new[] { new ContractMarker("town_a", "o1", "a:x", "S9") }));
            Assert.True(ContractMapMarkers.Changed(new[] { a }, new[] { new ContractMarker("town_a", "o1", "a:x", "S1", "LOA/x") }));
            Assert.True(ContractMapMarkers.Changed(new[] { a }, new[] { new ContractMarker("town_a", "o1", "a:x", "S1", null, 2) }));
            Assert.True(ContractMapMarkers.Changed(new[] { a }, new[] { new ContractMarker("town_a", "o1", "a:x", "S1", null, 0, 3) }));
            Assert.Equal(1, new ContractMarker("t", "o", "a:x", "S", null, 0, 0).Count);
            Assert.Equal(ContractMarker.MaxStars, new ContractMarker("t", "o", "a:x", "S", null, 9).Tier);
            Assert.Equal(0, new ContractMarker("t", "o", "a:x", "S", null, -1).Tier);
        }

        [Fact]
        public void TextWithoutATextIdOnlyWarns()
        {
            var set = _pack.Load("<Contract id=\"a:plain\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"Clear it\" description=\"Go\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            Assert.Equal(0, set.ErrorCount);
            Assert.Equal(2, set.Issues.Count(i => i.IsWarning));
            Assert.NotNull(set.Contracts.Find("a:plain"));
        }

        [Fact]
        public void ALaterPackCanRemoveAContract()
        {
            var set = _pack.Load("<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:clear\" mode=\"remove\"/>");

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Null(set.Contracts.Find("a:clear"));
        }
    }

    public class ContractServiceTests : IDisposable
    {
        private const string Clear = "<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" days=\"10\" purposes=\"loa:mercenary\" title=\"{=a_t}Clear\" description=\"{=a_d}Go\">\n"
            + "  <Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-6\" parties=\"2\"/>\n"
            + "  <Tier level=\"2\" renown=\"100\" gold=\"900\" prestige=\"80\" relation=\"8\" failRelation=\"-8\" parties=\"3\"/>\n"
            + "</Contract>";

        private readonly ContractPack _pack = new ContractPack();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakeContractJournal _journal = new FakeContractJournal();
        private readonly FakeClock _clock = new FakeClock();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly ContractState _state = new ContractState();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private readonly ModifierService _modifiers;
        private readonly List<ContractEnd> _ends = new List<ContractEnd>();
        private ContentSet _set = null!;
        private string? _purpose;
        private int _seed = 5;
        private bool _counting = true;

        public ContractServiceTests()
        {
            _parties.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("bandit_chief", 1) };
            _modifiers = new ModifierService(_clock);
            _state.Ended += e => _ends.Add(e);
            _registry.Ended += (r, reason) =>
            {
                if (_counting)
                {
                    Service().OnSpawnEnded(r, reason);
                }
            };
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body = Clear)
        {
            _set = _pack.Load(body);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        private PartySpawner Spawner() => new PartySpawner(_registry, _set.Spawns, _parties, new SeededRandom(11), _clock);

        // A new service each time, as LoaServices.Contracts makes one per call; the seed moves on so rolls differ.
        private ContractService Service() =>
            new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers, new SeededRandom(_seed++), _clock, _purpose);

        private ActiveContract StartOk(int tier = 1)
        {
            var result = Service().StartDirect("a:clear", tier, "town_a");
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        private void Beat(string partyId) => Spawner().OnPartyDestroyed(partyId);

        private ContractOffer Post(string town = "town_a") => Assert.Single(Service().Refresh(town));

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, false, true)]
        [InlineData(false, true, true)]
        public void AnOwnKillsContractCountsOnlyThePlayersBands(bool byPlayer, bool besideAllies, bool counts)
        {
            Use("<Contract id=\"a:own\" type=\"beat_parties\" spawn=\"a:raiders\" ownKills=\"true\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"500\" parties=\"1\"/></Contract>");
            var service = Service();
            var result = service.StartDirect("a:own", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            var band = Assert.Single(result.Contract!.PartyIds);
            Assert.True(service.TracksPlayerKill(band));

            if (besideAllies)
            {
                service.OnBattleResult(new[] { band }, true);
            }

            _registry.End(band, byPlayer ? SpawnEndReason.DefeatedByPlayer : SpawnEndReason.Defeated);

            Assert.Empty(_state.Active);
            Assert.Equal(counts, _world.Gold > 0);
        }

        [Theory]
        [InlineData(true, 4)]
        [InlineData(false, -3)]
        public void AVillageContractMovesAVillageNotablesStandingToo(bool won, int change)
        {
            Use("<Contract id=\"a:village\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\">"
                + "<Tier level=\"1\" gold=\"500\" parties=\"1\" relation=\"4\" failRelation=\"-3\"/></Contract>");
            _world.Notables["village_1"] = new List<string> { "headman_1" };
            _world.Notables["village_2"] = new List<string> { "headman_2" };
            var service = Service();
            var result = service.StartDirect("a:village", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            var contract = result.Contract!;
            var headman = contract.TargetId == "village_1" ? "headman_1" : "headman_2";

            _registry.End(contract.PartyIds[0], won ? SpawnEndReason.Defeated : SpawnEndReason.Expired);

            Assert.Equal(change, _world.Relations[headman]);
            Assert.Equal(change, _world.Relations[contract.GiverId]);
        }

        [Theory]
        [InlineData(10, ContractOutcome.Succeeded)]
        [InlineData(9, ContractOutcome.Failed)]
        public void CargoMustAllArrive(int carried, ContractOutcome expected)
        {
            Use("<Contract id=\"a:haul\" type=\"transport\" cargo=\"item:wool\" cargoAmount=\"10\" title=\"{=t}T\" description=\"{=d}D\">"
                + "<Tier level=\"1\" gold=\"100\" prestige=\"10\" relation=\"1\" failRelation=\"-1\"/></Contract>");
            TownsInARow(3);
            _world.KnownItems.Add("wool");
            _world.Kin["town_0"] = new List<string> { "town_0", "town_1", "town_2" };
            var started = Service().StartDirect("a:haul", 1, "town_0");
            Assert.True(started.Ok, started.Error);
            var contract = started.Contract!;
            Assert.Equal(10, _world.PlayerItemCount("wool"));

            _world.Items["wool"] = carried;
            Service().OnArrived(contract.TargetId);

            Assert.Equal(expected, Assert.Single(_ends).Outcome);
            Assert.Equal(expected == ContractOutcome.Succeeded ? 0 : carried, _world.PlayerItemCount("wool"));
            Assert.Equal(expected == ContractOutcome.Failed, _world.CrimeChanges.Count > 0);
        }

        private ActiveContract TakeVenture(string type)
        {
            Use("<Contract id=\"a:venture\" type=\"" + type + "\" title=\"{=t}T\" description=\"{=d}D\"><Post chance=\"1\"/>"
                + "<Tier level=\"1\" gold=\"100\" prestige=\"10\" relation=\"1\" failRelation=\"-1\"/></Contract>");
            _world.Notables["town_a"] = new List<string> { "boss" };
            var result = Service().Accept(Post().Id);
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ABoardGameContractIsSettledByTheGame(bool playerWon)
        {
            var contract = TakeVenture("win_board_game");

            Service().OnBoardGameOver(contract.TargetId, playerWon);

            Assert.Equal(playerWon ? ContractOutcome.Succeeded : ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AnAlleyContractNeedsAnAlleyToTakeAndSucceedsWhenItIsTaken()
        {
            _world.Alley = true;
            var contract = TakeVenture("take_alley");

            Service().OnAlleyTaken(contract.TargetId);

            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void ASmithingOrderIsPaidOnlyForAForgedWeapon()
        {
            var contract = TakeVenture("smith_weapon");
            Assert.NotNull(Service().HandOverSmithOrder(contract.Id));
            Assert.Empty(_ends);

            _world.Forged = true;

            Assert.Null(Service().HandOverSmithOrder(contract.Id));
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
        }

        private ActiveContract TakeTournament()
        {
            Use("<Contract id=\"a:tourney\" type=\"win_tournament\" title=\"{=t}T\" description=\"{=d}D\"><Post chance=\"1\"/>"
                + "<Tier level=\"3\" gold=\"100\" prestige=\"10\" relation=\"1\" failRelation=\"-1\"/></Contract>");
            _world.Notables["town_a"] = new List<string> { "boss" };
            Assert.Empty(Service().Refresh("town_a"));
            _world.Tournaments.Add("town_a");
            var offer = Post();
            var result = Service().Accept(offer.Id);
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ATournamentContractIsSettledByWhoWinsIt(bool playerWon)
        {
            var contract = TakeTournament();

            Service().OnTournamentFinished(contract.TargetId, playerWon);

            Assert.Empty(_state.Active);
            Assert.Equal(playerWon ? ContractOutcome.Succeeded : ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void ATournamentCalledOffCancelsItsContract()
        {
            var contract = TakeTournament();
            _world.Tournaments.Clear();

            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void ATownHoldsOneOfferFromANotable()
        {
            Use();

            var offer = Post();

            Assert.Equal("a:clear", offer.TemplateId);
            Assert.Equal(1, offer.Tier); // renown 0 opens tier 1 only
            Assert.Equal(2, offer.Parties);
            Assert.Contains(offer.TargetId, _world.Villages["town_a"]);
            Assert.Contains(offer.GiverId, _world.Notables["town_a"]);
            Assert.Single(Service().Board("town_a"));
            Assert.Single(Service().Refresh("town_a"));
        }

        [Fact]
        public void AnOfferLapsesAfterTenDays()
        {
            Use();
            var first = Post();

            _clock.Now += ContractService.OfferDays - 1;
            Assert.Equal(first.Id, Assert.Single(Service().Board("town_a")).Id);

            _clock.Now += 1;
            Assert.Empty(Service().Board("town_a"));
        }

        [Fact]
        public void OffersFromDeadGiversOrRaidedVillagesAreDropped()
        {
            Use();
            var offer = Post();
            _world.Dead.Add(offer.GiverId);
            Assert.Empty(Service().Board("town_a"));

            _world.Dead.Clear();
            offer = Post();
            _world.Villages["town_a"].Remove(offer.TargetId);
            Assert.Empty(Service().Board("town_a"));
        }

        [Fact]
        public void SeenOffersAreMarkedSavedAndDroppedWithTheOffer()
        {
            Use();
            var offer = Post();
            Assert.False(_state.WasSeen(offer.Id));
            _state.MarkSeen(new[] { offer.Id, "loa_offer_999" });
            Assert.True(_state.WasSeen(offer.Id));
            Assert.False(_state.WasSeen("loa_offer_999"));

            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            Assert.True(loaded.WasSeen(offer.Id));

            _clock.Now += ContractService.OfferDays;
            Service().Board("town_a");
            Assert.False(_state.WasSeen(offer.Id));
            Assert.DoesNotContain(_state.Save(), l => l.StartsWith("S|", StringComparison.Ordinal));
        }

        [Fact]
        public void ACompanyTakesAnOfferOffTheBoardAtItsBasePay()
        {
            Use();
            var offer = Post();
            _state.MarkSeen(new[] { offer.Id });
            var board = new LOA.Systems.NpcAdventurers.ContractBoardForNpcs(Service());
            var seen = Assert.Single(board.Offers());
            Assert.True(seen.SeenByPlayer);
            Assert.True(seen.EnemyMen > 0);
            Assert.True(seen.Gold > 0);

            Assert.NotNull(board.Take(offer.Id));
            Assert.Empty(Service().Board("town_a"));
            Assert.Null(board.Take(offer.Id));
            Assert.False(Service().Accept(offer.Id).Ok);
        }

        [Fact]
        public void NoBoardOutsideATownOrWithNoVillages()
        {
            Use();
            Assert.Empty(Service().Board("village_1"));
            Assert.Empty(Service().Refresh("village_1"));
            _world.Villages["town_a"].Clear();
            Assert.Empty(Service().Refresh("town_a"));
        }

        private const string Always = "<Contract id=\"a:always\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Post chance=\"1\"/><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>";

        private void Towns(int count)
        {
            _world.Notables.Clear();
            _world.Villages.Clear();
            for (var i = 0; i < count; i++)
            {
                // Enough notables that one offer per giver never limits a board.
                _world.Notables["town_" + i] = Enumerable.Range(0, ContractService.MaxOffersPerTown).Select(n => $"notable_{i}_{n}").ToList();
                _world.Villages["town_" + i] = new List<string> { "village_1" };
            }
        }

        [Theory]
        [InlineData(3, 6)]
        [InlineData(10, 6)]
        [InlineData(15, 7)]
        [InlineData(52, 26)]
        public void TheMapHoldsOneOfferForEveryTwoTownsAndAtLeastSix(int towns, int cap)
        {
            Use(Always);
            Towns(towns);
            Assert.Equal(cap, Service().MapCap);
        }

        [Fact]
        public void PostingStopsAtTheMapCapWithAtMostThreeOffersPerTown()
        {
            Use(Always);
            Towns(12);

            // The five towns nearest the player post one a day each, until the map holds its cap of six.
            Assert.Equal(ContractService.NearOfferTowns, Service().PostDaily());
            Assert.Equal(1, Service().PostDaily());
            Assert.Equal(0, Service().PostDaily());

            Assert.Equal(6, _state.Offers.Count);
            Assert.All(_state.Offers.GroupBy(o => o.TownId), g => Assert.True(g.Count() <= ContractService.MaxOffersPerTown));

            // Once they lapse, the towns post again.
            _clock.Now += ContractService.OfferDays;
            Assert.Equal(ContractService.NearOfferTowns, Service().PostDaily());
        }

        [Fact]
        public void WithoutANeedWorkIsRare()
        {
            Use();
            Towns(1);
            var posted = 0;
            for (var i = 0; i < 2000; i++)
            {
                posted += Service().PostDaily();
                _state.ClearOffers();
            }

            // The default chance is 2% a day.
            Assert.InRange(posted / 2000.0, 0.01, 0.032);
        }

        // Towns in a row along the x axis, 10 apart.
        private void TownsInARow(int count)
        {
            Towns(count);
            for (var i = 0; i < count; i++)
            {
                _world.Positions["town_" + i] = new MapPoint(i * 10, 0);
            }
        }

        private const string Hard = "<Contract id=\"a:hard\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Post chance=\"1\"/>"
            + "<Tier level=\"1\" gold=\"1\" parties=\"2\"/><Tier level=\"3\" gold=\"9\" parties=\"3\"/></Contract>";

        [Fact]
        public void OnlyTownsNearThePlayerPostWork()
        {
            Use(Always);
            TownsInARow(20);
            _world.PlayerPos = new MapPoint(41, 0); // nearest five: town_4, town_5, town_3, town_6, town_2

            for (var day = 0; day < 30; day++)
            {
                Service().PostDaily();
                Assert.All(_state.Offers, o => Assert.Contains(o.TownId, new[] { "town_2", "town_3", "town_4", "town_5", "town_6" }));
                _state.ClearOffers();
            }
        }

        [Fact]
        public void AnOfferIsTakenDownWhenThePlayerRidesAway()
        {
            Use(Always);
            TownsInARow(20);
            _world.PlayerPos = new MapPoint(0, 0);
            Service().PostDaily();
            Assert.Equal(ContractService.NearOfferTowns, _state.Offers.Count);

            // Still among the ten nearest: kept.
            _world.PlayerPos = new MapPoint(30, 0);
            Service().PostDaily();
            Assert.Contains(_state.Offers, o => o.TownId == "town_0");

            // Far off: taken down, and the towns near the player post instead.
            _world.PlayerPos = new MapPoint(150, 0);
            Service().PostDaily();
            Assert.DoesNotContain(_state.Offers, o => o.TownId == "town_0" || o.TownId == "town_1" || o.TownId == "town_2");
            Assert.Contains(_state.Offers, o => o.TownId == "town_15");
        }

        [Fact]
        public void HardOffersCanBePostedFarAwayAndStayUp()
        {
            Use(Hard);
            TownsInARow(20);
            _world.Renown = 1000;
            _world.PlayerPos = new MapPoint(0, 0);
            var near = new[] { "town_0", "town_1", "town_2", "town_3", "town_4" };

            ContractOffer? far = null;
            for (var day = 0; day < 300 && far == null; day++)
            {
                Service().PostDaily();
                far = _state.Offers.FirstOrDefault(o => !near.Contains(o.TownId));
                if (far == null)
                {
                    _state.ClearOffers();
                }
            }

            Assert.NotNull(far);
            Assert.True(far!.Tier >= ContractService.FarTierLevel);

            // It stays up wherever the player goes.
            _world.PlayerPos = new MapPoint(190, 0);
            Service().PostDaily();
            Assert.Contains(_state.Offers, o => o.Id == far.Id);
        }

        [Fact]
        public void ATownBoardNeverHoldsMoreThanTwoOffersOfOneType()
        {
            Use(Always);
            Towns(1);

            for (var day = 0; day < 10; day++)
            {
                Service().PostDaily();
            }

            Assert.Equal(ContractService.MaxSameTypePerTown, _state.OffersIn("town_0").Count);
            Assert.Equal(2, ContractService.MaxSameTypePerTown);
        }

        [Fact]
        public void ATownBoardNeverHoldsMoreThanThreeOffersOfOneLevel()
        {
            Use(Always);
            Towns(1);
            Service().PostDaily();
            var first = _state.OffersIn("town_0")[0];
            _state.RemoveOffer(first.Id);
            for (var i = 0; i < ContractService.MaxSameLevelPerTown; i++)
            {
                _state.AddOffer(new ContractOffer("loa_offer_lvl" + i, "town_0", first.TemplateId, 1, first.GiverId, first.TargetId, first.Parties, first.CreatedDay));
            }

            for (var day = 0; day < 10; day++)
            {
                Service().PostDaily();
            }

            Assert.Equal(3, ContractService.MaxSameLevelPerTown);
            Assert.Equal(ContractService.MaxSameLevelPerTown, _state.OffersIn("town_0").Count(o => o.Tier == 1));
        }

        [Fact]
        public void ATownBoardHoldsUpToFiveOffers()
        {
            Use(Always);
            Towns(1);
            Assert.Equal(5, ContractService.MaxOffersPerTown);

            // A full board of five (filled directly, as the content here has one type) takes no more offers, even forced.
            Service().PostDaily();
            var first = _state.OffersIn("town_0")[0];
            for (var i = 0; _state.OffersIn("town_0").Count < ContractService.MaxOffersPerTown; i++)
            {
                _state.AddOffer(new ContractOffer("loa_offer_fill" + i, "town_0", first.TemplateId, first.Tier, first.GiverId, first.TargetId, first.Parties, first.CreatedDay));
            }

            for (var day = 0; day < 10; day++)
            {
                Service().PostDaily();
            }

            Assert.Equal(5, _state.OffersIn("town_0").Count);
        }

        [Fact]
        public void EnteringATownAfterLongAwayPostsWorkThereAndNearby()
        {
            Use(Always);
            TownsInARow(20);
            _world.PlayerPos = new MapPoint(100, 0);

            // A first visit posts 1 to 3 offers, the first in the town itself, the rest in its nearest towns.
            var posted = Service().OnTownEntered("town_10");
            Assert.InRange(posted, 1, ContractService.MaxVisitOffers);
            Assert.NotEmpty(_state.OffersIn("town_10"));
            Assert.All(_state.Offers, o => Assert.Contains(o.TownId, new[] { "town_8", "town_9", "town_10", "town_11", "town_12" }));
            Assert.Equal(_clock.Now, _state.LastVisit("town_10"));

            // Back within the visit days: nothing new.
            _clock.Now += ContractService.DefaultVisitDays - 1;
            Assert.Equal(0, Service().OnTownEntered("town_10"));

            // Away long enough since the last visit: new work.
            _clock.Now += ContractService.DefaultVisitDays;
            Assert.InRange(Service().OnTownEntered("town_10"), 1, ContractService.MaxVisitOffers);
        }

        [Fact]
        public void EveryVisitPostsWorkWhenTheSettingIsZero()
        {
            Use(Always);
            TownsInARow(20);
            var service = Service();
            service.VisitDays = 0;

            Assert.True(service.OnTownEntered("town_10") > 0);
            _state.ClearOffers();
            Assert.True(service.OnTownEntered("town_10") > 0);
            Assert.Equal(0, service.OnTownEntered("village_1"));
        }

        [Fact]
        public void VisitsSurviveASaveAndLoad()
        {
            Use(Always);
            TownsInARow(3);
            _clock.Now = 42.5;
            Service().OnTownEntered("town_1");

            var loaded = new ContractState();
            loaded.Load(_state.Save());

            Assert.Equal(42.5, loaded.LastVisit("town_1"));
            Assert.Null(loaded.LastVisit("town_2"));
        }

        [Fact]
        public void ALordWhoseHomeIsTheTownCanGiveWorkThere()
        {
            Use("<Contract id=\"a:lord\" type=\"beat_parties\" spawn=\"a:raiders\" givers=\"lord\" target=\"town\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"500\" parties=\"2\"/></Contract>");
            Assert.Empty(Service().Refresh("town_a"));
            _world.HomeLords["town_a"] = new List<string> { "home_lord" };

            Assert.Equal("home_lord", Post().GiverId);
        }

        [Fact]
        public void WithoutAPlayerPlaceEveryTownMayPost()
        {
            Use(Always);
            TownsInARow(20);
            _world.PlayerPos = null;
            var towns = new HashSet<string>();
            for (var day = 0; day < 50; day++)
            {
                Service().PostDaily();
                towns.UnionWith(_state.Offers.Select(o => o.TownId));
                _state.ClearOffers();
            }

            Assert.True(towns.Count > 3);
        }

        private readonly FakeSettlementWorld _settlements = new FakeSettlementWorld();
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        [Theory]
        [InlineData("", 0.9f, true)]
        [InlineData(" chance=\"0.25\"", 0.24f, true)]
        [InlineData(" chance=\"0.25\"", 0.25f, false)]
        public void AcceptanceQueuesOneChallengeWithTheContractScopesWhenItsChancePasses(string chance, float roll, bool queues)
        {
            var contract = Clear.Replace("</Contract>", $"<OnAccept><Effect type=\"start_event\" event=\"a:trial\"{chance}/></OnAccept></Contract>");
            _set = _pack.Load(contract, events: "<Event id=\"a:trial\" title=\"{=a_title}Trial\" text=\"{=a_body}Trial\" trigger=\"followup\">"
                + "<Option id=\"try\" text=\"{=a_option}Try\"><Check skill=\"Roguery\" difficulty=\"70\"/></Option></Event>");
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
            var queue = new EventState();
            var events = new EventService(_set.Events, _set.EventCategories, queue, new SeededRandom(13), _clock, id => _kit.Context(id));
            var service = new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers,
                new SeededRandom(14), _clock, _purpose, id =>
                {
                    var context = _kit.Context(id);
                    context.Events = events;
                    context.Random = new ScriptedRandom().Floats(roll);
                    return context;
                });
            Assert.False(service.StartDirect("a:clear", 5, "town_a").Ok);
            Assert.Empty(queue.Queue);
            var result = service.StartDirect("a:clear", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            if (!queues)
            {
                Assert.Empty(queue.Queue);
                return;
            }

            var queued = Assert.Single(queue.Queue);
            Assert.Equal(active.SpawnOwner, queued.Owner);
            Assert.Equal(active.GiverId, queued.Heroes["giver"]);
            Assert.Equal(active.TownId, queued.Settlements["town"]);
            Assert.Equal(active.TargetId, queued.Settlements["target"]);
            Assert.Equal("a:trial", queued.EventId);
        }

        [Theory]
        [InlineData(0, "a:first")]
        [InlineData(1, "a:second")]
        [InlineData(2, "a:third")]
        public void AcceptanceCanQueueOneChallengePickedFromAList(int pick, string expected)
        {
            const string Option = "<Option id=\"try\" text=\"{=a_option}Try\"><Check skill=\"Scouting\" difficulty=\"70\"/></Option>";
            var contract = Clear.Replace("</Contract>",
                "<OnAccept><Effect type=\"start_event\" event=\"a:first a:second  a:third\" days=\"1.5\" chance=\"0.75\"/></OnAccept></Contract>");
            _set = _pack.Load(contract, events:
                $"<Event id=\"a:first\" title=\"{{=a_t1}}One\" text=\"{{=a_b1}}One\" trigger=\"followup\">{Option}</Event>"
                + $"<Event id=\"a:second\" title=\"{{=a_t2}}Two\" text=\"{{=a_b2}}Two\" trigger=\"followup\">{Option}</Event>"
                + $"<Event id=\"a:third\" title=\"{{=a_t3}}Three\" text=\"{{=a_b3}}Three\" trigger=\"followup\">{Option}</Event>");
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
            var queue = new EventState();
            var events = new EventService(_set.Events, _set.EventCategories, queue, new SeededRandom(13), _clock, id => _kit.Context(id));
            var service = new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers,
                new SeededRandom(14), _clock, _purpose, id =>
                {
                    var context = _kit.Context(id);
                    context.Events = events;
                    context.Random = new ScriptedRandom().Floats(0.5f).Ints(pick);
                    return context;
                });

            var result = service.StartDirect("a:clear", 1, "town_a");

            Assert.True(result.Ok, result.Error);
            Assert.Equal(expected, Assert.Single(queue.Queue).EventId);
        }

        [Fact]
        public void AnEventListWithABadIdIsReported()
        {
            var contract = Clear.Replace("</Contract>", "<OnAccept><Effect type=\"start_event\" event=\"a:trial Not An Id\"/></OnAccept></Contract>");
            _set = _pack.Load(contract, events: "<Event id=\"a:trial\" title=\"{=a_title}Trial\" text=\"{=a_body}Trial\" trigger=\"followup\">"
                + "<Option id=\"try\" text=\"{=a_option}Try\"/></Event>");
            Assert.True(_set.ErrorCount > 0);
        }

        private const string TaskContract = "<Contract id=\"a:task\" type=\"task\" days=\"4\" title=\"{=a_t}Task\" description=\"{=a_d}Do it\">"
            + "<Tier level=\"1\" gold=\"400\" prestige=\"20\" relation=\"3\" failRelation=\"-2\"/>"
            + "<OnAccept><Effect type=\"start_event\" event=\"a:dilemma\"/></OnAccept></Contract>";

        private const string Dilemma = "<Event id=\"a:dilemma\" title=\"{=a_dt}Dilemma\" text=\"{=a_db}Dilemma\" trigger=\"followup\" waitForSettlement=\"town\">"
            + "<Option id=\"try\" text=\"{=a_do}Try\"><Check skill=\"Charm\" difficulty=\"60\"/>"
            + "<Effects><Effect type=\"end_contract\" outcome=\"success\"/></Effects>"
            + "<OnFailure><Effect type=\"end_contract\" outcome=\"failure\"/></OnFailure></Option></Event>";

        [Theory]
        [InlineData("success", ContractOutcome.Succeeded)]
        [InlineData("failure", ContractOutcome.Failed)]
        [InlineData("cancel", ContractOutcome.Cancelled)]
        public void ATaskContractWorksInItsOwnTownAndItsDilemmaSettlesIt(string outcome, ContractOutcome expected)
        {
            _set = _pack.Load(TaskContract, events: Dilemma);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
            var template = _set.Contracts.Find("a:task")!;
            Assert.Equal(ContractType.Task, template.Type);
            Assert.Equal(ContractTarget.Town, template.Target);
            Assert.True(ContractTemplate.TakesNoSpawn(template.Type));

            var queue = new EventState();
            var events = new EventService(_set.Events, _set.EventCategories, queue, new SeededRandom(13), _clock, id => _kit.Context(id));
            ContractService? service = null;
            service = new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers,
                new SeededRandom(14), _clock, _purpose, id =>
                {
                    var context = _kit.Context(id);
                    context.Events = events;
                    return context;
                });
            var accepted = service.StartDirect("a:task", 1, "town_a");
            Assert.True(accepted.Ok, accepted.Error);
            var contract = accepted.Contract!;
            Assert.Equal("town_a", contract.TargetId);
            Assert.Empty(contract.PartyIds);
            var queued = Assert.Single(queue.Queue);
            Assert.Equal("a:dilemma", queued.EventId);
            Assert.Equal(contract.SpawnOwner, queued.Owner);

            // The dilemma runs with the contract as its owner, as a queued follow-up does.
            var dilemma = _kit.Context("event:a:dilemma");
            dilemma.SpawnOwner = queued.Owner;
            dilemma.EndContract = (id, end) => service.End(id, end, "test");
            var effect = _kit.Effect($"<Effect type=\"end_contract\" outcome=\"{outcome}\"/>")!;
            Assert.True(effect.Apply(dilemma).Applied);
            Assert.Empty(_state.Active);
            Assert.Equal(expected, Assert.Single(_ends).Outcome);
            Assert.Equal(expected == ContractOutcome.Succeeded ? 400 : 0, _world.Gold);

            // A second settle finds the contract gone.
            Assert.False(effect.Apply(dilemma).Applied);
        }

        [Fact]
        public void EndContractOutsideAContractsEventDoesNothingAndChecksItsOutcome()
        {
            var effect = _kit.Effect("<Effect type=\"end_contract\" outcome=\"success\"/>")!;
            var called = false;
            var context = _kit.Context("event:a:other");
            context.EndContract = (id, end) => called = true;
            Assert.False(effect.Apply(context).Applied);
            context.SpawnOwner = "chain:a:story";
            Assert.False(effect.Apply(context).Applied);
            Assert.False(called);
            context.SpawnOwner = "contract:c_1";
            context.EndContract = null;
            Assert.False(effect.Apply(context).Applied);

            Assert.Null(_kit.Effect("<Effect type=\"end_contract\" outcome=\"won\"/>"));
            Assert.Null(_kit.Effect("<Effect type=\"end_contract\"/>"));
        }

        [Theory]
        [InlineData(" spawn=\"a:raiders\"")]
        [InlineData(" item=\"item:grain\"")]
        public void ATaskContractTakesNoSpawnOrItem(string extra)
        {
            _set = _pack.Load(TaskContract.Replace(" days=\"4\"", " days=\"4\"" + extra), events: Dilemma);
            Assert.True(_set.ErrorCount > 0);
        }

        private ContractService Scripted() =>
            new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers, new SeededRandom(_seed++), _clock, _purpose,
                id =>
                {
                    var context = _kit.Context(id);
                    context.Settlements = _settlements;
                    return context;
                });

        private const string Hungry = "<Contract id=\"a:grain\" type=\"deliver\" item=\"item:grain\" target=\"town\" givers=\"notable lord\" days=\"15\" title=\"{=a_t}T\" description=\"{=a_d}D\">\n"
            + "  <Post chance=\"1\"><Condition type=\"settlement_stat\" stat=\"food\" below=\"40\"/></Post>\n"
            + "  <Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"6\" failRelation=\"-4\" amount=\"20\"/>\n"
            + "  <OnSuccess><Effect type=\"change_settlement\" stat=\"food\" value=\"40\"/><Effect type=\"change_power\" value=\"5\" scope=\"giver\"/></OnSuccess>\n"
            + "  <OnFail><Effect type=\"change_settlement\" stat=\"loyalty\" value=\"-3\"/></OnFail>\n"
            + "</Contract>";

        [Fact]
        public void ATownPostsWorkItNeeds()
        {
            Use(Hungry);

            // town_a's food is 20, below 40.
            Assert.Equal(1, Scripted().PostDaily());
            var offer = Assert.Single(_state.Offers);
            Assert.Equal("town_a", offer.TargetId);
            Assert.Equal(20, offer.Parties);

            _state.ClearOffers();
            _settlements.Stats["town_a"][SettlementStat.Food] = 60;
            Assert.Equal(0, Scripted().PostDaily());
            Assert.False(Assert.Single(Scripted().Needs("town_a")).Needed);

            // Without scripts a contract with a need is never posted.
            _settlements.Stats["town_a"][SettlementStat.Food] = 20;
            Assert.Equal(0, Service().PostDaily());
            Assert.Equal("scripts are not set up", Assert.Single(Service().Needs("town_a")).Reason);
        }

        [Fact]
        public void TheTownsLordCanGiveWorkAndPaysByClanWealth()
        {
            Use("<Contract id=\"a:lord\" type=\"beat_parties\" spawn=\"a:raiders\" givers=\"lord\" target=\"town\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"500\" parties=\"2\"/></Contract>");
            Assert.Empty(Service().Refresh("town_a")); // no lord to give it
            _world.Lords["town_a"] = "lord_1";
            _world.ClanGolds["lord_1"] = 60000;

            var offer = Post();
            var quote = Service().Quote(offer)!;

            Assert.Equal("lord_1", offer.GiverId);
            Assert.Equal("town_a", offer.TargetId);
            Assert.True(quote.LordGiver);
            Assert.Equal(2f, quote.PayFactor, 3);
            Assert.Equal(1000, quote.Gold);
            var started = Service().Accept(offer.Id);
            Assert.Equal(1000, started.Contract!.Gold);
        }

        [Fact]
        public void EachGiverPostsAtMostOneOfferOnATownsBoard()
        {
            Use();
            _world.Notables["town_a"] = new List<string> { "boss" };

            var board = Service().FillBoards("town_a");

            Assert.Equal("boss", Assert.Single(board).GiverId);
        }

        [Fact]
        public void TheOwningClansOtherLordsAndLadiesGiveWorkToo()
        {
            Use("<Contract id=\"a:lord\" type=\"beat_parties\" spawn=\"a:raiders\" givers=\"lord\" target=\"town\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"500\" parties=\"2\"/></Contract>");
            _world.Lords["town_a"] = "lord_1";
            _world.ClanLords["town_a"] = new List<string> { "lady_1" };

            var givers = Service().FillBoards("town_a").Select(o => o.GiverId).OrderBy(g => g, StringComparer.Ordinal).ToList();

            Assert.Equal(new[] { "lady_1", "lord_1" }, givers);
        }

        [Fact]
        public void APowerfulNotablePaysMore()
        {
            Use();
            _world.Notables["town_a"] = new List<string> { "rich" };
            _world.Power["rich"] = 300;

            var quote = Service().Quote(Post())!;

            Assert.False(quote.LordGiver);
            Assert.Equal(1.8f, quote.PayFactor, 3);
            Assert.Equal(900, quote.Gold);
        }

        [Theory]
        [InlineData(0f, 0.6f)]
        [InlineData(100f, 1f)]
        [InlineData(200f, 1.4f)]
        [InlineData(1000f, 1.8f)]
        public void NotablePayFollowsPower(float power, float factor) => Assert.Equal(factor, ContractService.NotablePay(power), 3);

        [Theory]
        [InlineData(-5000, 0.8f)]
        [InlineData(0, 0.8f)]
        [InlineData(10000, 1f)]
        [InlineData(35000, 1.5f)]
        [InlineData(900000, 2f)]
        public void LordPayFollowsClanGold(int gold, float factor) => Assert.Equal(factor, ContractService.LordPay(gold), 3);

        [Fact]
        public void ADeliveryIsWonByHandingOverTheGoods()
        {
            Use(Hungry);
            var offer = Assert.Single(Scripted().Refresh("town_a"));
            var contract = Scripted().Accept(offer.Id).Contract!;

            Assert.Empty(contract.PartyIds);
            Assert.Equal(0, _registry.Count);
            Assert.Single(Scripted().DeliveriesIn("town_a"));
            Assert.Empty(Scripted().DeliveriesIn("town_b"));

            _world.Items["grain"] = 12;
            Assert.Equal(12, Scripted().Carried(contract));
            Assert.Contains("12 of 20", Scripted().Deliver(contract.Id));
            Assert.Equal(12, _world.Items["grain"]);

            // A delivery has no parties, so reconciling a save leaves it alone.
            Assert.Equal((0, 0, 0), Scripted().Reconcile());

            _world.Items["grain"] = 25;
            Assert.Null(Scripted().Deliver(contract.Id));

            Assert.Equal(5, _world.Items["grain"]);
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            // Handed over at once: an exceptional success, 500 Ãƒâ€” 1.5.
            Assert.Equal(750, _world.Gold);
            Assert.Equal(60f, _settlements.Stats["town_a"][SettlementStat.Food], 3);
            Assert.NotNull(Scripted().Deliver(contract.Id));
        }

        [Fact]
        public void FailingRunsTheFailEffects()
        {
            Use(Hungry);
            var offer = Assert.Single(Scripted().Refresh("town_a"));
            var contract = Scripted().Accept(offer.Id).Contract!;

            Assert.True(Scripted().Abandon(contract.Id));

            Assert.Equal(57f, _settlements.Stats["town_a"][SettlementStat.Loyalty], 3);
            Assert.Equal(20f, _settlements.Stats["town_a"][SettlementStat.Food], 3);
        }

        [Fact]
        public void ADeliveryOfAnItemTheGameLacksIsNeverPosted()
        {
            Use(Hungry);
            _world.KnownItems.Clear();
            Assert.Empty(Scripted().Refresh("town_a"));
        }

        [Fact]
        public void RenownOpensHigherTiersAndTheyComeUpMoreOften()
        {
            Use();
            _world.Renown = 100;
            var tiers = new List<int>();
            for (var i = 0; i < 200; i++)
            {
                tiers.AddRange(Service().Refresh("town_a").Select(o => o.Tier));
            }

            var twos = tiers.Count(t => t == 2);
            Assert.InRange(twos / (double)tiers.Count, 0.55, 0.78); // weights 1 and 2: about two in three
            _world.Renown = 99;
            Assert.All(Service().Refresh("town_a"), o => Assert.Equal(1, o.Tier));
        }

        [Fact]
        public void BoardsNowAndThenPreviewAHighTierBeyondRenown()
        {
            Use(Clear.Replace("</Contract>",
                "  <Tier level=\"3\" renown=\"350\" gold=\"2000\" prestige=\"180\" relation=\"10\" failRelation=\"-10\" parties=\"3\"/>\n"
                + "  <Tier level=\"4\" renown=\"700\" gold=\"3500\" prestige=\"300\" relation=\"12\" failRelation=\"-12\" parties=\"4\"/>\n"
                + "</Contract>"));
            _world.Renown = 0;
            var offers = new List<ContractOffer>();
            for (var i = 0; i < 400; i++)
            {
                offers.AddRange(Service().Refresh("town_a"));
            }

            var previews = offers.Where(o => o.Tier >= 3).ToList();
            Assert.DoesNotContain(offers, o => o.Tier == 2); // a preview is 3 stars or more, never the next tier up
            Assert.InRange(previews.Count / (double)offers.Count, 0.001, 0.04);
            Assert.Contains(previews, o => o.Tier == 3);
            Assert.Contains(previews, o => o.Tier == 4);
            Assert.True(Service().Quote(previews[0])!.AboveRenown);
            Assert.False(Service().Quote(offers.First(o => o.Tier == 1))!.AboveRenown);

            // Once renown opens every tier there is nothing left to preview.
            _world.Renown = 1000;
            Assert.All(Enumerable.Range(0, 50).SelectMany(_ => Service().Refresh("town_a")), o => Assert.False(Service().Quote(o)!.AboveRenown));
        }

        [Fact]
        public void PrestigeBuysATierAboveWhatRenownOpens()
        {
            Use();
            var service = Service();
            Assert.Equal(2, service.HarderWorkLevel());
            Assert.Equal(2 * ContractService.HarderWorkPrestigePerLevel, service.HarderWorkCost());

            _prestige.Load(50f);
            Assert.Null(service.AskHarderWork("town_a", out var block));
            Assert.Equal(HarderWorkBlock.NotEnoughPrestige, block);
            Assert.Equal(50f, _prestige.Amount, 3);

            _prestige.Load(500f);
            var offer = Service().AskHarderWork("town_a", out block);
            Assert.NotNull(offer);
            Assert.Equal(HarderWorkBlock.None, block);
            Assert.Equal(2, offer!.Tier);
            Assert.Equal(500f - (2 * ContractService.HarderWorkPrestigePerLevel), _prestige.Amount, 3);

            // Once renown opens every tier, the highest is what Prestige buys.
            _world.Renown = 100;
            Assert.Equal(2, Service().HarderWorkLevel());
            Assert.Equal(HarderWorkBlock.NoWork, Service().CanAskHarderWork("not_a_town"));
        }

        [Fact]
        public void HarderWorkNeedsRoomOnTheBoard()
        {
            Use();
            _prestige.Load(5000f);
            for (var i = 0; i < ContractService.MaxSameTypePerTown; i++)
            {
                Assert.NotNull(Service().AskHarderWork("town_a", out _));
                _state.LastHarderDay = null; // past the cooldown, without the offers lapsing
            }

            // The test content has one contract type, so fill the rest of the board directly.
            while (_state.OffersIn("town_a").Count < ContractService.MaxOffersPerTown)
            {
                var first = _state.OffersIn("town_a")[0];
                _state.AddOffer(new ContractOffer("loa_offer_fill" + _state.OffersIn("town_a").Count, "town_a", first.TemplateId, first.Tier,
                    first.GiverId, first.TargetId, first.Parties, first.CreatedDay));
            }

            Assert.Null(Service().AskHarderWork("town_a", out var block));
            Assert.Equal(HarderWorkBlock.BoardFull, block);
        }

        [Fact]
        public void HarderWorkCostsThreeTimesAndRestsFifteenDaysAcrossTheMap()
        {
            // Batch 3, doubled: 240 Prestige a level, then 15 days before the player can call on their name in any town.
            Use();
            _world.Notables["town_b"] = new List<string> { "notable_b" };
            _prestige.Load(5000f);
            Assert.Equal(240, ContractService.HarderWorkPrestigePerLevel);
            Assert.NotNull(Service().AskHarderWork("town_a", out _));

            _clock.Now += ContractService.HarderWorkCooldownDays - 1;
            Assert.Equal(HarderWorkBlock.Cooldown, Service().CanAskHarderWork("town_b"));
            Assert.Equal(1, Service().HarderWorkDaysLeft());
            Assert.Null(Service().AskHarderWork("town_b", out var block));
            Assert.Equal(HarderWorkBlock.Cooldown, block);

            _clock.Now += 1;
            Assert.Equal(0, Service().HarderWorkDaysLeft());
            Assert.Equal(HarderWorkBlock.None, Service().CanAskHarderWork("town_b"));
            Assert.NotNull(Service().AskHarderWork("town_a", out _));
        }

        [Fact]
        public void TheHarderWorkCooldownIsSaved()
        {
            _state.LastHarderDay = 42.5d;
            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            Assert.Equal(42.5d, loaded.LastHarderDay);
            Assert.Null(new ContractState().LastHarderDay);
        }

        [Fact]
        public void TheSucceededCountIsSavedAndOldSavesStartAtZero()
        {
            // Batch 4 note 5: a D|count line; a save from before it has none.
            Assert.DoesNotContain(_state.Save(), l => l.StartsWith("D|", StringComparison.Ordinal));
            _state.Succeeded = 37;
            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            Assert.Equal(37, loaded.Succeeded);
            Assert.Equal(0, new ContractState().Succeeded);
            loaded.Clear();
            Assert.Equal(0, loaded.Succeeded);
        }

        [Fact]
        public void CriminalWorkComesOnlyFromCriminals()
        {
            // Batch 3: givers="criminal" is gang leaders and notables of bad character; the adapter decides who is one.
            Use(Clear.Replace("days=\"10\"", "days=\"10\" givers=\"criminal\""));
            _world.Criminals.Add("notable_3");
            for (var i = 0; i < 50; i++)
            {
                Assert.Equal("notable_3", Assert.Single(Service().Refresh("town_a")).GiverId);
            }

            _world.Criminals.Clear();
            Assert.Empty(Service().Refresh("town_a"));
        }

        [Fact]
        public void CriminalsAreNotCountedTwice()
        {
            Use(Clear.Replace("days=\"10\"", "days=\"10\" givers=\"notable criminal\""));
            _world.Notables["town_a"] = new List<string> { "boss" };
            _world.Criminals.Add("boss");
            Assert.Equal("boss", Assert.Single(Service().Refresh("town_a")).GiverId);
        }

        [Theory]
        [InlineData("criminal", true, true)]
        [InlineData("notable criminal", true, true)]
        [InlineData("notable criminal", false, false)]
        [InlineData("notable", true, false)]
        public void CrimeAppliesOnceForAcceptedCriminalWorkInThePostingTown(string givers, bool criminalGiver, bool addsCrime)
        {
            Use(Clear.Replace("days=\"10\"", $"days=\"10\" givers=\"{givers}\""));
            _world.Notables["town_a"] = new List<string> { "boss" };
            if (criminalGiver)
            {
                _world.Criminals.Add("boss");
            }

            var offer = Post();
            Assert.NotEqual(offer.TownId, offer.TargetId);
            Assert.Equal(addsCrime, Service().Quote(offer)!.AddsCrime);
            _parties.CreateFailure = "no room";
            Assert.False(Service().Accept(offer.Id).Ok);
            Assert.Empty(_world.CrimeChanges);

            _parties.CreateFailure = null;
            var accepted = Assert.IsType<ActiveContract>(Service().Accept(offer.Id).Contract);
            Assert.Equal(addsCrime, accepted.CriminalWork);
            var restored = new ContractState();
            Assert.Equal(0, restored.Load(_state.Save()));
            _world.Criminals.Clear();
            Assert.Equal(addsCrime, Service().IsCriminalWork(Assert.Single(restored.Active)));
            Assert.False(Service().Accept(offer.Id).Ok);
            if (addsCrime)
            {
                Assert.Equal(("town_a", (float)ContractService.CriminalAcceptanceCrime), Assert.Single(_world.CrimeChanges));
            }
            else
            {
                Assert.Empty(_world.CrimeChanges);
            }
        }

        [Fact]
        public void LikedNotablesAndFittingPurposesComeUpMoreOften()
        {
            Use(Clear + "\n<Contract id=\"a:other\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");
            _world.Notables["town_a"] = new List<string> { "friend", "stranger" };
            _world.Relations["friend"] = 60;
            _purpose = "loa:mercenary";
            var firstGivers = new List<string>();
            var templates = new List<string>();
            for (var i = 0; i < 400; i++)
            {
                var offers = Service().Refresh("town_a");
                firstGivers.Add(offers[0].GiverId);
                templates.AddRange(offers.Select(o => o.TemplateId));
            }

            // Weights 80 and 20 for the first pick; 30 and 10 for the purpose.
            Assert.InRange(firstGivers.Count(g => g == "friend") / 400.0, 0.72, 0.88);
            Assert.InRange(templates.Count(t => t == "a:clear") / (double)templates.Count, 0.67, 0.83);
        }

        [Fact]
        public void CampPurposeBoostsTheDailyPostingRollBeforeAnyWeightedPick()
        {
            Use();
            Towns(1);
            _purpose = "loa:mercenary";
            var posted = 0;
            for (var index = 0; index < 2000; index++)
            {
                posted += Service().PostDaily();
                _state.ClearOffers();
            }

            Assert.InRange(posted / 2000d, 0.043, 0.077);
        }

        [Fact]
        public void AQuoteRaisesPayAndRatesTheDanger()
        {
            Use();
            _modifiers.Add(new Modifier(StatKeys.ContractGold, 0.2f, ModifierKind.Percent, "test:gold", "Test"));
            _modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.5f, ModifierKind.Percent, "test:prestige", "Test"));
            var offer = Post();

            var quote = Service().Quote(offer)!;

            Assert.Equal(600, quote.Gold);
            Assert.Equal(60, quote.Prestige);
            Assert.Equal(Spawner().PreviewSize("a:raiders", 1) * 2, quote.EnemyMen);
            Assert.Equal(20, quote.PlayerMen);
            Assert.Equal(ContractService.DangerOf(quote.EnemyMen, 20), quote.Danger);
        }

        [Fact]
        public void PayAndPrestigeForOneKindOfContractAddToTheGeneralBonus()
        {
            Use();
            _modifiers.Add(new Modifier(StatKeys.ContractGold, 0.2f, ModifierKind.Percent, "test:gold", "Test"));
            _modifiers.Add(new Modifier(StatKeys.ContractGoldBeatParties, 0.1f, ModifierKind.Percent, "test:fight", "Test"));
            _modifiers.Add(new Modifier(StatKeys.ContractGoldDeliver, 1f, ModifierKind.Percent, "test:deliver", "Test"));
            _modifiers.Add(new Modifier(StatKeys.ContractPrestigeBeatParties, 0.5f, ModifierKind.Percent, "test:fame", "Test"));
            _modifiers.Add(new Modifier(StatKeys.ContractPrestigeMissive, 1f, ModifierKind.Percent, "test:missive", "Test"));
            var offer = Post();

            var quote = Service().Quote(offer)!;

            // 500 x (1 + 0.2 + 0.1); the delivery bonus does not touch a fighting contract.
            Assert.Equal(650, quote.Gold);
            Assert.Equal(60, quote.Prestige);
        }

        [Theory]
        [InlineData(ContractType.BeatParties, StatKeys.ContractGoldBeatParties, StatKeys.ContractPrestigeBeatParties)]
        [InlineData(ContractType.Deliver, StatKeys.ContractGoldDeliver, StatKeys.ContractPrestigeDeliver)]
        [InlineData(ContractType.Escort, StatKeys.ContractGoldEscort, StatKeys.ContractPrestigeEscort)]
        [InlineData(ContractType.Missive, StatKeys.ContractGoldMissive, StatKeys.ContractPrestigeMissive)]
        public void EachKindOfContractHasItsOwnPayAndPrestigeStat(ContractType type, string gold, string prestige)
        {
            Assert.Equal(gold, StatKeys.ContractGoldOf(type));
            Assert.Equal(prestige, StatKeys.ContractPrestigeOf(type));
        }

        [Theory]
        [InlineData(10, 20, ContractDanger.Low)]
        [InlineData(15, 20, ContractDanger.Moderate)]
        [InlineData(25, 20, ContractDanger.High)]
        [InlineData(40, 20, ContractDanger.Deadly)]
        [InlineData(5, 0, ContractDanger.Deadly)]
        public void DangerFollowsTheRatioOfMen(int enemy, int player, ContractDanger expected) =>
            Assert.Equal(expected, ContractService.DangerOf(enemy, player));

        [Fact]
        public void AcceptingSpawnsThePartiesNearTheVillageAndOpensTheQuest()
        {
            Use();
            var offer = Post();

            var result = Service().Accept(offer.Id);

            Assert.True(result.Ok, result.Error);
            var contract = result.Contract!;
            // Two parties' worth of men come as one group, so the player can't take them one at a time.
            Assert.Single(contract.PartyIds);
            Assert.Equal(1, contract.Parties);
            var group = Assert.Single(_parties.Created);
            Assert.Equal(Spawner().PreviewSize("a:raiders", 1) * 2, group.Troops.Sum(t => t.Value));
            Assert.All(_registry.OwnedBy(contract.SpawnOwner), r => Assert.Equal(_clock.Now + 10 + ContractService.PartyExtraDays, r.ExpiresDay, 3));
            Assert.All(_parties.Created, o => Assert.True(o.Position.DistanceTo(_world.Positions[offer.TargetId]) < 10));
            Assert.Equal(_clock.Now + 10, contract.DueDay);
            Assert.Equal(500, contract.Gold);
            Assert.Null(_state.FindOffer(offer.Id));
            Assert.Contains(contract.Id, _journal.Open);
        }

        [Fact]
        public void AFailedSpawnRemovesThePartiesAndKeepsTheOffer()
        {
            Use();
            var offer = Post();
            _parties.CreateFailure = "no room";

            var result = Service().Accept(offer.Id);

            Assert.False(result.Ok);
            Assert.Contains("no room", result.Error);
            Assert.Equal(0, _registry.Count);
            Assert.Empty(_state.Active);
            Assert.NotNull(_state.FindOffer(offer.Id));
            Assert.Empty(_journal.Open);
            Assert.Empty(_ends);
        }

        [Fact]
        public void NoMoreThanThreeContractsAtOnce()
        {
            Use();
            for (var i = 0; i < ContractService.MaxActive; i++)
            {
                StartOk();
            }

            Assert.Equal(AcceptBlock.TooMany, Service().CanAccept());
            Assert.False(Service().StartDirect("a:clear", 1, "town_a").Ok);
        }

        [Fact]
        public void BeatingEveryPartyPaysGoldPrestigeAndRelation()
        {
            Use();
            _modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.5f, ModifierKind.Percent, "test:prestige", "Test"));
            var contract = StartOk();
            // A bonus that ends after accepting doesn't change the pay.
            _modifiers.RemoveSource("test:prestige");

            // Past the first quarter of the 10 days, so a plain success: the quoted pay.
            _clock.Now += 6;
            Beat(contract.PartyIds[0]);

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Succeeded, end.Outcome);
            Assert.False(end.Exceptional);
            Assert.Equal(500, _world.Gold);
            Assert.Equal(60, _prestige.Whole);
            Assert.Equal(5, _world.RelationWithPlayer(contract.GiverId));
            Assert.Empty(_state.Active);
            Assert.Contains($"close:{contract.Id}:Succeeded", _journal.Calls);
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(2, 0)]
        [InlineData(3, 5)]
        [InlineData(4, 10)]
        [InlineData(5, 15)]
        public void ThreeStarContractsAndUpAddClanRenownOnSuccess(int level, int renown)
        {
            var tiers = string.Concat(Enumerable.Range(1, 5).Select(l =>
                $"  <Tier level=\"{l}\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-6\" parties=\"1\"/>\n"));
            Use("<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" days=\"10\" title=\"{=a_t}Clear\" description=\"{=a_d}Go\">\n" + tiers + "</Contract>");
            var contract = StartOk(level);
            _clock.Now += 6;
            Beat(contract.PartyIds[0]);

            Assert.Equal(renown, Assert.Single(_ends).Renown);
            Assert.Equal(renown, _world.Renown, 3);
        }

        [Fact]
        public void ContentCanSetATiersRenownGain()
        {
            Use(Clear.Replace("<Tier level=\"1\" gold", "<Tier level=\"1\" renownGain=\"7\" gold"));
            var contract = StartOk();
            _clock.Now += 6;
            foreach (var party in contract.PartyIds.ToList())
            {
                Beat(party);
            }

            Assert.Equal(7, _world.Renown, 3);
        }

        [Fact]
        public void FinishingInTheFirstQuarterOfTheTimeIsAnExceptionalSuccessThatPaysHalfAgain()
        {
            Use();
            var contract = StartOk();
            _clock.Now += 2.5;
            Beat(contract.PartyIds[0]);

            var end = Assert.Single(_ends);
            Assert.True(end.Exceptional);
            Assert.Equal(750, end.Gold);
            Assert.Equal(750, _world.Gold);
            Assert.Equal(60, _prestige.Whole);
        }

        [Theory]
        [InlineData(0d, true)]
        [InlineData(2.5d, true)]
        [InlineData(2.51d, false)]
        [InlineData(10d, false)]
        public void AnExceptionalSuccessIsDoneWithinAQuarterOfTheTime(double daysTaken, bool exceptional)
        {
            var contract = new ActiveContract("c", "t", 1, "giver", "town", "target", 1, 0d, 10d, 100, 40, 5, -6);
            Assert.Equal(exceptional, ContractService.IsExceptional(contract, daysTaken));
            Assert.Equal(150, ContractService.ExceptionalAmount(100));
            Assert.Equal(62, ContractService.ExceptionalAmount(41));
        }

        [Fact]
        public void CriminalAndLordSuccessesRoundTripSeparately()
        {
            _state.RecordSuccess(criminal: true, lordCulture: null);
            _state.RecordSuccess(criminal: false, lordCulture: "empire");
            _state.RecordSuccess(criminal: false, lordCulture: "empire");
            _state.RecordSuccess(criminal: false, lordCulture: "sturgia");
            _state.RecordSuccess(criminal: false, lordCulture: null);

            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            Assert.Equal(5, loaded.Succeeded);
            Assert.Equal(1, loaded.CriminalSucceeded);
            Assert.Equal(2, loaded.LordContracts("empire"));
            Assert.Equal(1, loaded.LordContracts("sturgia"));
            Assert.Equal(0, loaded.LordContracts("aserai"));

            Assert.Equal(0, loaded.Load(new[] { "D|42" }));
            Assert.Equal(42, loaded.Succeeded);
            Assert.Equal(0, loaded.CriminalSucceeded);
            Assert.Empty(loaded.LordContractsByCulture);
        }

        [Fact]
        public void RunningOutOfTimeFailsAndCostsRelation()
        {
            Use();
            var contract = StartOk();

            _clock.Now += 9.9;
            Service().DailyTick();
            Assert.Single(_state.Active);

            _clock.Now += 0.1;
            Service().DailyTick();

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Failed, end.Outcome);
            Assert.Equal(-6, _world.RelationWithPlayer(contract.GiverId));
            Assert.Equal(0, _world.Gold);
            Assert.Equal(0, _registry.OwnedBy(contract.SpawnOwner).Count(r => !r.Releasing));
        }

        [Fact]
        public void APartyThatRunsOutOfTimeFailsTheContract()
        {
            Use();
            var contract = StartOk();

            _registry.End(contract.PartyIds[0], SpawnEndReason.Expired);

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void APartyThatVanishesCancelsWithNoPenalty()
        {
            Use();
            var contract = StartOk();

            _registry.End(contract.PartyIds[0], SpawnEndReason.Missing);

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Cancelled, end.Outcome);
            Assert.Equal(0, _world.RelationWithPlayer(contract.GiverId));
        }

        [Fact]
        public void ADeadGiverCancelsTheContract()
        {
            Use();
            var contract = StartOk();
            _world.Dead.Add(contract.GiverId);

            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AbandoningCountsAsAFailure()
        {
            Use();
            var contract = StartOk();

            Assert.True(Service().Abandon(contract.Id));
            Assert.False(Service().Abandon(contract.Id));

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
            Assert.Equal(-6, _world.RelationWithPlayer(contract.GiverId));
        }

        [Fact]
        public void TheGameEndingTheQuestEndsTheContractOnce()
        {
            Use();
            var a = StartOk();
            var b = StartOk();

            Service().OnQuestEnded(a.Id, timedOut: true);
            Service().OnQuestEnded(a.Id, timedOut: true);
            Service().OnQuestEnded(b.Id, timedOut: false);

            Assert.Equal(new[] { ContractOutcome.Failed, ContractOutcome.Cancelled }, _ends.Select(e => e.Outcome));
        }

        [Fact]
        public void CancelAllEndsEveryContractAndClearsTheBoards()
        {
            Use();
            Post();
            StartOk();
            StartOk();

            Assert.Equal(2, Service().CancelAll("switched off"));

            Assert.All(_ends, e => Assert.Equal(ContractOutcome.Cancelled, e.Outcome));
            Assert.Empty(_state.Offers);
            Assert.Empty(_journal.Open);
        }

        [Fact]
        public void TheConsoleCanEndAContractEitherWay()
        {
            Use();
            var a = StartOk();
            var b = StartOk();

            Assert.True(Service().End(a.Id, ContractOutcome.Succeeded));
            Assert.True(Service().End(b.Id, ContractOutcome.Cancelled));
            Assert.False(Service().End("nope", ContractOutcome.Failed));

            // Ended at once: an exceptional success, 500 Ãƒâ€” 1.5.
            Assert.Equal(750, _world.Gold);
            Assert.Equal(new[] { ContractOutcome.Succeeded, ContractOutcome.Cancelled }, _ends.Select(e => e.Outcome));
            // Batch 4: only the success counts towards mercenary offers.
            Assert.Equal(1, _state.Succeeded);
        }

        [Fact]
        public void ReconcileCancelsContractsWithNoPartiesAndFixesTheQuestLog()
        {
            Use();
            var kept = StartOk();
            var lost = StartOk();
            // As if the save lost them: gone from the spawner without the contract hearing of it.
            _counting = false;
            foreach (var id in lost.PartyIds.ToList())
            {
                _registry.End(id, SpawnEndReason.Missing);
            }

            _counting = true;

            _journal.Open.Remove(kept.Id);
            _journal.Open.Add("loa_contract_999");

            var (cancelled, reopened, closed) = Service().Reconcile();

            Assert.Equal((1, 1, 1), (cancelled, reopened, closed));
            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
            Assert.Contains(kept.Id, _journal.Open);
            Assert.Contains("orphan:loa_contract_999", _journal.Calls);
        }

        [Fact]
        public void StateSurvivesASaveAndLoad()
        {
            Use();
            Post();
            var contract = StartOk(1);

            var lines = _state.Save();
            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(lines.Concat(new[] { "A|broken", "X|what", "B|town_a|3" })) - 2);

            Assert.Equal(_state.NextId, loaded.NextId);
            Assert.Equal(_state.Offers.Select(o => o.Id), loaded.Offers.Select(o => o.Id));
            // C07 board lines ("B") still load, and are dropped.
            Assert.DoesNotContain(_state.Save(), l => l.StartsWith("B|", StringComparison.Ordinal));
            var copy = loaded.Find(contract.Id)!;
            Assert.Equal(contract.Defeated, copy.Defeated);
            Assert.Equal(contract.PartyIds, copy.PartyIds);
            Assert.Equal(contract.DueDay, copy.DueDay);
            Assert.Equal(contract.Gold, copy.Gold);
            Assert.Equal(contract.Prestige, copy.Prestige);
            Assert.Equal(contract.FailRelation, copy.FailRelation);
        }

        [Fact]
        public void IdsThatCantBeSavedAreRefused()
        {
            Use();
            _world.Notables["town_a"] = new List<string> { "bad|id" };

            var result = Service().StartDirect("a:clear", 1, "town_a");

            Assert.False(result.Ok);
            Assert.Equal(0, _registry.Count);
        }
    }

    public class PrestigeTests
    {
        [Fact]
        public void GainIsRaisedByBonusesAndSpendingNeverGoesBelowZero()
        {
            var clock = new FakeClock();
            var modifiers = new ModifierService(clock);
            modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.25f, ModifierKind.Percent, "test", "Test"));
            var store = new PrestigeStore();

            Assert.Equal(50f, store.Gain(40, modifiers), 3);
            Assert.Equal(10f, store.Gain(10, null), 3);
            Assert.False(store.TrySpend(61));
            Assert.True(store.TrySpend(60));
            Assert.Equal(0, store.Whole);
        }

        [Fact]
        public void DailyPrestigeSumsTheBonusAndIsNeverNegative()
        {
            var modifiers = new ModifierService(new FakeClock());
            Assert.Equal(0f, PrestigeStore.Daily(modifiers));

            modifiers.Add(new Modifier(StatKeys.PrestigeDaily, 0.5f, ModifierKind.Flat, "a", "A"));
            modifiers.Add(new Modifier(StatKeys.PrestigeDaily, 1f, ModifierKind.Flat, "b", "B"));
            Assert.Equal(1.5f, PrestigeStore.Daily(modifiers), 3);

            modifiers.Add(new Modifier(StatKeys.PrestigeDaily, -5f, ModifierKind.Flat, "c", "C"));
            Assert.Equal(0f, PrestigeStore.Daily(modifiers));
        }

        [Fact]
        public void LoadingIgnoresBadValues()
        {
            var store = new PrestigeStore();
            store.Load(-5);
            Assert.Equal(-5, store.Whole); // a debt is kept
            store.Load(float.NaN);
            Assert.Equal(0, store.Whole);
            store.Load(12.5f);
            Assert.Equal(12, store.Whole);
            store.Load(null);
            Assert.Equal(0, store.Whole);
        }

        [Fact]
        public void TheEffectAndConditionUseThePlayersPrestige()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            context.Prestige = new PrestigeStore();

            Assert.False(kit.Check("<Condition type=\"prestige_at_least\" value=\"30\"/>", context).Passed);
            Assert.True(kit.Effect("<Effect type=\"add_prestige\" value=\"30\"/>")!.Apply(context).Applied);
            Assert.True(kit.Check("<Condition type=\"prestige_at_least\" value=\"30\"/>", context).Passed);
            kit.Effect("<Effect type=\"add_prestige\" value=\"-100\"/>")!.Apply(context);
            Assert.Equal(-70, context.Prestige.Whole); // a loss can take Prestige below zero
            Assert.False(kit.Check("<Condition type=\"prestige_at_least\" value=\"0\"/>", context).Passed);
            Assert.False(context.Prestige.TrySpend(10));
            Assert.Null(kit.Effect("<Effect type=\"add_prestige\" value=\"0\"/>"));
            Assert.False(kit.Effect("<Effect type=\"add_prestige\" value=\"5\"/>")!.Apply(kit.Context()).Applied);
        }
    }
}
