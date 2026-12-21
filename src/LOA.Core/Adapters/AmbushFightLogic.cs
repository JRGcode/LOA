using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    /// <summary>
    /// The player alone against a few bandits on foot. It does the spawning SandBox's AlleyFightMissionHandler does
    /// (refs/1.5.7) without that handler's calls into the alley system. BattleEndLogic reads it to know when a side is down.
    /// </summary>
    internal sealed class AmbushFightLogic : MissionLogic, IMissionAgentSpawnLogic
    {
        private readonly IReadOnlyList<CharacterObject> _bandits;
        private readonly Action<bool> _finish;
        private readonly List<Agent> _alive = new List<Agent>();
        private Agent? _player;
        private bool _playerDown;
        private bool _spawned;

        public AmbushFightLogic(IReadOnlyList<CharacterObject> bandits, Action<bool> finish)
        {
            _bandits = bandits;
            _finish = finish;
        }

        public BattleSideEnum PlayerSide => BattleSideEnum.Defender;

        public override void EarlyStart()
        {
            base.EarlyStart();
            var bandits = Clan.BanditFactions.First();
            Mission.Teams.Add(BattleSideEnum.Defender, Clan.PlayerClan.Color, Clan.PlayerClan.Color2, Clan.PlayerClan.Banner);
            Mission.Teams.Add(BattleSideEnum.Attacker, bandits.Color, bandits.Color2, bandits.Banner);
            Mission.PlayerTeam = Mission.DefenderTeam;
        }

        public override void AfterStart()
        {
            Mission.GetDeploymentPlan<DefaultMissionDeploymentPlan>(out var plan);
            plan.AddTroops(Mission.DefenderTeam, FormationClass.Infantry, 1);
            plan.AddTroops(Mission.AttackerTeam, FormationClass.Infantry, _bandits.Count);
            Mission.DeploymentPlan.MakeDefaultDeploymentPlans();
        }

        public override void OnRenderingStarted()
        {
            Mission.SetMissionMode(MissionMode.Battle, atStart: true);
            Mission.PlayerEnemyTeam.SetIsEnemyOf(Mission.PlayerTeam, isEnemyOf: true);
            _player = Spawn(CharacterObject.PlayerCharacter, isPlayerSide: true);
            foreach (var bandit in _bandits)
            {
                _alive.Add(Spawn(bandit, isPlayerSide: false));
            }

            _spawned = true;
#if !GAME_1_4
            Mission.OnInitialSpawnCompleted();
#endif
            Mission.PlayerEnemyTeam.MasterOrderController.SelectAllFormations();
            Mission.PlayerEnemyTeam.MasterOrderController.SetOrder(OrderType.Charge);
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (affectedAgent == _player)
            {
                _playerDown = true;
            }
            else
            {
                _alive.Remove(affectedAgent);
            }
        }

        public override InquiryData OnEndMissionRequest(out bool canLeave)
        {
            canLeave = true;
            if (_playerDown || _alive.Count == 0)
            {
                return null!;
            }

            return new InquiryData("", GameTexts.FindText("str_give_up_fight").ToString(), true, true,
                GameTexts.FindText("str_ok").ToString(), GameTexts.FindText("str_cancel").ToString(), Mission.OnEndMissionResult, null);
        }

        protected override void OnEndMission() => _finish(_spawned && !_playerDown && _alive.Count == 0);

        private Agent Spawn(CharacterObject character, bool isPlayerSide)
        {
            var agent = Mission.SpawnTroop(new SimpleAgentOrigin(character), isPlayerSide, hasFormation: true, spawnWithHorse: false,
                isReinforcement: false, 0, 0, isAlarmed: true, wieldInitialWeapons: true, null, null);
            agent.SetTeam(isPlayerSide ? Mission.PlayerTeam : Mission.PlayerEnemyTeam, sync: true);
            if (agent.IsAIControlled)
            {
                agent.SetWatchState(Agent.WatchState.Alarmed);
            }

            return agent;
        }

        public void StartSpawner(BattleSideEnum side)
        {
        }

        public void StopSpawner(BattleSideEnum side)
        {
        }

        public bool IsSideSpawnEnabled(BattleSideEnum side) => true;

        public bool IsSideDepleted(BattleSideEnum side) =>
            _spawned && (side == BattleSideEnum.Attacker ? _alive.Count == 0 : _playerDown);

        public float GetReinforcementInterval(BattleSideEnum side = BattleSideEnum.None) => float.MaxValue;

        public IEnumerable<IAgentOriginBase> GetAllTroopsForSide(BattleSideEnum side) => Enumerable.Empty<IAgentOriginBase>();

        public int GetNumberOfPlayerControllableTroops() => 1;

        public bool GetSpawnHorses(BattleSideEnum side) => false;
    }
}
