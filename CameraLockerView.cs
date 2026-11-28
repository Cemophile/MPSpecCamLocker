using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.Screens;

namespace MPSpecCamLocker
{
    [DefaultView]
    public class CameraLockerView : MissionView
    {
        private bool _isPerspectiveLocked;
        private MissionPeer _cachedPeer;
        private Team _cachedTeam;

        // Oyunun kendi spectator kamera kilidi (StreamerToolsLite ile ayni yontem):
        // MissionScreen.SetCameraLockState(true) + _missionCameraModeLogic = null.
        private static readonly FieldInfo CameraModeLogicField =
            typeof(MissionScreen).GetField("_missionCameraModeLogic",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private GauntletLayer _menuLayer;
        private SpectatorMenuVM _menuVM;
        private bool _isMenuOpen;
        private float _menuRefreshTimer = 0f;

        private GauntletLayer _crosshairLayer;
        private SpectatorCrosshairVM _customCrosshairVM;

        public override void OnMissionScreenInitialize()
        {
            base.OnMissionScreenInitialize();

            // Load custom hotkeys
            Settings.Load();

            MissionScreen.SetCustomAgentListToSpectateGatherer(
                new MissionScreen.GatherCustomAgentListToSpectateDelegate(SpectatableAgents));
        }

        private bool IsObserving()
        {
            if (_cachedPeer == null)
                return true;
            return _cachedPeer.ControlledAgent == null || !_cachedPeer.ControlledAgent.IsActive();
        }

        private void CloseMenu()
        {
            if (_menuLayer != null)
            {
                _menuLayer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Invalid);
                MissionScreen.RemoveLayer(_menuLayer);
                _menuLayer = null;
            }
            _isMenuOpen = false;
        }

        private void ForceSpectateAgent(Agent target)
        {
            if (target == null) return;

            PropertyInfo prop = typeof(MissionScreen).GetProperty("LastFollowedAgent", BindingFlags.Public | BindingFlags.Instance);
            if (prop != null)
            {
                MethodInfo setter = prop.GetSetMethod(true);
                setter?.Invoke(MissionScreen, new object[] { target });
            }

            CloseMenu();
        }

        private void ToggleCrosshair(bool show)
        {
            if (show && _crosshairLayer == null)
            {
                _customCrosshairVM = new SpectatorCrosshairVM();
                _crosshairLayer = new GauntletLayer("GauntletLayer", 10, false);
                _crosshairLayer.LoadMovie("SpectatorCrosshairPrefab", _customCrosshairVM);
                MissionScreen.AddLayer(_crosshairLayer);
            }
            else if (!show && _crosshairLayer != null)
            {
                MissionScreen.RemoveLayer(_crosshairLayer);
                _crosshairLayer = null;
                _customCrosshairVM = null;
            }
        }

        private void SetNativeCameraLock(bool locked)
        {
            if (MissionScreen == null) return;

            MissionScreen.SetCameraLockState(locked);

            if (CameraModeLogicField == null) return;

            if (locked)
            {
                CameraModeLogicField.SetValue(MissionScreen, null);
            }
            else
            {
                ICameraModeLogic modeLogic = Mission.Current?.MissionBehaviors
                    .FirstOrDefault(b => b is ICameraModeLogic) as ICameraModeLogic;
                CameraModeLogicField.SetValue(MissionScreen, modeLogic);
            }
        }

        private void SetPerspectiveLock(bool locked, bool announce)
        {
            if (_isPerspectiveLocked == locked) return;

            _isPerspectiveLocked = locked;
            SetNativeCameraLock(locked);
            ToggleCrosshair(locked);

            if (announce)
            {
                InformationManager.DisplayMessage(
                    new InformationMessage("CamLock: " + (locked ? "ON" : "OFF"),
                        Color.ConvertStringToColor("#FFFF0000")));
            }
        }

        public override void OnMissionScreenFinalize()
        {
            if (_isPerspectiveLocked)
                SetPerspectiveLock(false, false);
            CloseMenu();
            ToggleCrosshair(false);
            base.OnMissionScreenFinalize();
        }

        public override void OnMissionScreenTick(float dt)
        {
            if (Mission.Current == null) return;

            if (_isMenuOpen && _menuVM != null)
            {
                if (_menuVM.IsListeningForKey())
                {
                    foreach (InputKey key in Enum.GetValues(typeof(InputKey)))
                    {
                        if (Input.IsKeyReleased(key))
                        {
                            _menuVM.AssignKey(key);
                            break;
                        }
                    }
                    return;
                }

                _menuRefreshTimer += dt;
                if (_menuRefreshTimer >= 1.0f)
                {
                    _menuVM.RefreshPlayers();
                    _menuRefreshTimer = 0f;
                }
            }

            if (_cachedPeer == null)
                _cachedPeer = GetMyMissionPeer();

            if (_cachedPeer != null && _cachedTeam != _cachedPeer.Team)
                _cachedTeam = _cachedPeer.Team;

            bool isObserving = IsObserving();
            bool isTrueSpectator = IsSpectator();

            if (Input.IsKeyReleased(Settings.MenuKey) && isTrueSpectator)
            {
                _isMenuOpen = !_isMenuOpen;

                if (_isMenuOpen)
                {
                    if (_menuVM == null)
                    {
                        _menuVM = new SpectatorMenuVM(ForceSpectateAgent);
                    }
                    else
                    {
                        _menuVM.RefreshPlayers();
                    }

                    _menuLayer = new GauntletLayer("GauntletLayer", 100, false);
                    _menuLayer.LoadMovie("SpectatorMenuPrefab", _menuVM);
                    _menuLayer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                    MissionScreen.AddLayer(_menuLayer);
                }
                else
                {
                    CloseMenu();
                }
            }

            if (!isTrueSpectator && _isMenuOpen)
            {
                CloseMenu();
            }

            if (Input.IsKeyReleased(Settings.CamLockKey) && isObserving)
            {
                SetPerspectiveLock(!_isPerspectiveLocked, true);
            }

            // Takima girersen / ajan kontrol edersen kilidi birak
            if (_isPerspectiveLocked && !isObserving)
            {
                SetPerspectiveLock(false, false);
                return;
            }

            if (!_isPerspectiveLocked) return;

            // Kamera hareketi tamamen oyunun kendi spectator kamerasinda.
            // Ajan degistirme (sol/sag tik) da oyunun kendisi tarafindan yapiliyor.
            Agent targetAgent = MissionScreen.LastFollowedAgent;
            bool isTargetValid = targetAgent != null && targetAgent.IsActive() && targetAgent.AgentVisuals != null;

            if (_customCrosshairVM != null && isTargetValid)
            {
                _customCrosshairVM.UpdateCrosshairState(targetAgent, dt);
            }
        }

        private MissionPeer GetMyMissionPeer()
        {
            foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
            {
                if (peer.IsMine)
                    return peer.GetComponent<MissionPeer>();
            }
            return null;
        }

        private bool IsSpectator()
        {
            if (_cachedPeer == null) return true;
            return _cachedTeam == null ||
                   (!_cachedTeam.IsDefender && !_cachedTeam.IsAttacker);
        }

        private List<Agent> SpectatableAgents(Agent forcedAgentToInclude)
        {
            try
            {
                if (Mission.Current == null || Mission.Current.Agents == null)
                    return new List<Agent>();

                Agent[] snapshot;
                try { snapshot = Mission.Current.Agents.ToArray(); }
                catch { return new List<Agent>(); }

                List<Agent> agents = new List<Agent>();
                Team myTeam = _cachedTeam ?? Agent.Main?.Team;

                int totalPlayers = GameNetwork.NetworkPeers.Count;

                bool canSpectateEveryone = totalPlayers >= 22;

                foreach (var x in snapshot)
                {
                    if (x == null || !x.IsActive() || !x.IsHuman) continue;

                    if (canSpectateEveryone)
                    {
                        agents.Add(x);
                    }
                    else
                    {
                        if (myTeam == null || x.Team == myTeam)
                        {
                            agents.Add(x);
                        }
                    }
                }

                if (forcedAgentToInclude != null && !agents.Contains(forcedAgentToInclude))
                    agents.Add(forcedAgentToInclude);

                return agents;
            }
            catch
            {
                return new List<Agent>();
            }
        }
    }
}