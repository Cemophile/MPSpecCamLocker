using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace MPSpecCamLocker
{
    public class SpectatorCrosshairVM : ViewModel
    {
        private float _crosshairOffset = 80f;
        private bool _isVisible = false;

        private float _aimingTimer = 0f;

        [DataSourceProperty]
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (value != _isVisible)
                {
                    _isVisible = value;
                    OnPropertyChangedWithValue(value, "IsVisible");
                }
            }
        }

        [DataSourceProperty]
        public float CrosshairOffset
        {
            get => _crosshairOffset;
            set
            {
                if (value != _crosshairOffset)
                {
                    _crosshairOffset = value;
                    OnPropertyChangedWithValue(value, "CrosshairOffset");
                    OnPropertyChangedWithValue(-value, "CrosshairOffsetNegative");
                }
            }
        }

        [DataSourceProperty]
        public float CrosshairOffsetNegative => -_crosshairOffset;

        public void UpdateCrosshairState(Agent targetAgent, float dt)
        {
            if (targetAgent == null || !targetAgent.IsActive())
            {
                IsVisible = false;
                _aimingTimer = 0f;
                return;
            }

            MissionWeapon wieldedWeapon = targetAgent.WieldedWeapon;

            if (wieldedWeapon.IsEmpty || wieldedWeapon.Item == null ||
                wieldedWeapon.CurrentUsageItem == null || !wieldedWeapon.CurrentUsageItem.IsRangedWeapon)
            {
                IsVisible = false;
                _aimingTimer = 0f;
                return;
            }

            ItemObject.ItemTypeEnum itemType = wieldedWeapon.Item.Type;
            bool isBow = itemType == ItemObject.ItemTypeEnum.Bow;
            bool isCrossbow = itemType == ItemObject.ItemTypeEnum.Crossbow;

            if (isCrossbow && wieldedWeapon.IsReloading)
            {
                IsVisible = false;
                _aimingTimer = 0f;
                return;
            }

            IsVisible = true;

            Agent.ActionCodeType upperAction = targetAgent.GetCurrentActionType(1);
            bool isAiming = upperAction == Agent.ActionCodeType.ReadyRanged ||
                            targetAgent.MovementFlags.HasAnyFlag(Agent.MovementControlFlag.AttackMask);

            if (isAiming)
            {
                _aimingTimer += dt;
            }
            else
            {
                _aimingTimer = 0f;
            }

            WeaponComponentData weaponData = wieldedWeapon.CurrentUsageItem;
            float weaponAccuracy = weaponData.Accuracy;

            int skillValue = 100;
            if (targetAgent.Character != null)
            {
                skillValue = targetAgent.Character.GetSkillValue(weaponData.RelevantSkill);
                if (skillValue < 1) skillValue = 100;
            }

            float maxSpread = 125f - (weaponAccuracy * 0.2f) - (skillValue * 0.05f);
            maxSpread = TaleWorlds.Library.MathF.Clamp(maxSpread, 75f, 130f);

            float minSpread = isCrossbow ? 8f : 18f;
            float baseSpread = maxSpread;

            if (isBow)
            {
                float drawTimeLimit = 1.55f;
                float steadyPhaseEnd = 3.0f;
                float fatigueDuration = 1.0f;

                if (_aimingTimer <= drawTimeLimit)
                {
                    float drawProgress = _aimingTimer / drawTimeLimit;
                    baseSpread = maxSpread - ((maxSpread - minSpread) * drawProgress);
                }
                else if (_aimingTimer <= steadyPhaseEnd)
                {
                    baseSpread = minSpread;
                }
                else
                {
                    float fatigueTimer = _aimingTimer - steadyPhaseEnd;
                    float fatigueProgress = TaleWorlds.Library.MathF.Clamp(fatigueTimer / fatigueDuration, 0f, 1f);
                    baseSpread = minSpread + ((maxSpread - minSpread) * fatigueProgress);
                }
            }
            else
            {
                float genericDrawTime = 0.5f;
                float drawProgress = TaleWorlds.Library.MathF.Clamp(_aimingTimer / genericDrawTime, 0f, 1f);
                baseSpread = maxSpread - ((maxSpread - minSpread) * drawProgress);
            }

            float speed = targetAgent.MovementVelocity.Length;
            float movementPenalty = speed * (14f - (skillValue * 0.03f));
            if (movementPenalty < 0) movementPenalty = 0;

            float targetOffset = baseSpread + movementPenalty;
            targetOffset = TaleWorlds.Library.MathF.Clamp(targetOffset, 8f, 160f);

            float lerpSpeed = isAiming ? 10f : 20f;
            float t = TaleWorlds.Library.MathF.Clamp(lerpSpeed * dt, 0f, 1f);

            CrosshairOffset = (CrosshairOffset * (1f - t)) + (targetOffset * t);
        }
    }
}