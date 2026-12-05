using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GHTimers
{
    [HarmonyPatch]
    internal static class CargoDeleteHud
    {
        private static readonly MethodInfo ResetItems = AccessTools.Method(typeof(HUDItem), "ResetItems");
        private static readonly MethodInfo ClearSlots = AccessTools.Method(typeof(HUDItem), "ClearSlots");
        private static readonly MethodInfo AddSlot = AccessTools.Method(typeof(HUDItem), "AddSlot", new[] { typeof(HUDItem.Action) });
        private static readonly MethodInfo ActivateMenu = AccessTools.Method(typeof(HUDItem), "Activate", System.Type.EmptyTypes);
        private static readonly FieldInfo DestroyStackButton = AccessTools.Field(typeof(HUDItem), "m_DestroyStackButton");
        private static readonly Color ConfirmHoverColor = new Color(1f, 0.82f, 0.34f);

        private static HUDItem _menu;
        private static Stand _cargo;
        private static int _count;
        private static HUDItemButton _confirmButton;
        private static Color _normalConfirmColor;

        internal static void Update()
        {
            if (_menu)
            {
                if (!_menu.m_Active || !IsSameCargo())
                    Close();
                else
                    UpdateConfirmFeedback();
                return;
            }

            if (!Input.GetMouseButtonDown(1) || Time.timeScale <= 0f)
                return;

            var triggerHud = HUDTrigger.GetNormal();
            var controller = TriggerController.Get();
            var menu = HUDItem.Get();
            if (!triggerHud || !triggerHud.isActiveAndEnabled || !controller || controller.IsGrabInProgress() || !menu || menu.m_Active)
                return;

            Trigger trigger = controller.GetBestTrigger();
            var slot = trigger as SleighStand;
            var stand = trigger as Stand;
            if (!slot && stand)
                slot = stand.m_StandParent as SleighStand;
            if (IsLoadedCartSlot(slot))
                Open(menu, slot.m_Stand);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HUDItem), "Activate", new[] { typeof(Item) })]
        private static bool AddCartMenu(HUDItem __instance, Item __0, ref bool __result)
        {
            var cargo = __0 as Stand;
            var slot = cargo ? cargo.m_StandParent as SleighStand : null;
            if (!IsLoadedCartSlot(slot) || slot.m_Stand != cargo)
                return true;

            __result = !__instance.m_Active && Open(__instance, cargo);
            return false;
        }

        private static bool Open(HUDItem menu, Stand cargo)
        {
            if (ResetItems == null || ClearSlots == null || AddSlot == null || ActivateMenu == null)
                return false;

            ResetItems.Invoke(menu, null);
            ClearSlots.Invoke(menu, null);
            menu.m_Item = cargo;
            if (cargo.m_CanTakeMax && cargo.GetNumitems() > 1)
                AddSlot.Invoke(menu, new object[] { HUDItem.Action.TakeAll });
            AddSlot.Invoke(menu, new object[] { HUDItem.Action.DestroyStack });
            _confirmButton = DestroyStackButton == null ? null : DestroyStackButton.GetValue(menu) as HUDItemButton;
            if (_confirmButton != null && _confirmButton.confirm)
                _normalConfirmColor = _confirmButton.confirm.color;
            _menu = menu;
            _cargo = cargo;
            _count = cargo.GetNumitems();
            ActivateMenu.Invoke(menu, null);
            return menu.m_Active;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(HUDItem), nameof(HUDItem.UpdateSelection))]
        private static void UpdateCargoConfirmHover(HUDItem __instance, ref HUDItemButton ___m_ActiveButton,
            HUDItemButton ___m_DestroyStackButton)
        {
            if (__instance != _menu || GreenHellGame.IsPadControllerActive() ||
                ___m_DestroyStackButton == null || !___m_DestroyStackButton.confirm_sel)
                return;

            bool hovered = IsConfirmHovered(___m_DestroyStackButton);
            if (hovered)
                ___m_ActiveButton = ___m_DestroyStackButton;
            ___m_DestroyStackButton.confirm_sel.SetActive(hovered);
        }

        private static void UpdateConfirmFeedback()
        {
            if (_confirmButton == null || !_confirmButton.confirm || GreenHellGame.IsPadControllerActive())
                return;

            bool hovered = IsConfirmHovered(_confirmButton);
            _confirmButton.confirm.color = hovered ? ConfirmHoverColor : _normalConfirmColor;
            if (_confirmButton.confirm_sel)
                _confirmButton.confirm_sel.SetActive(hovered);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(HUDItem), nameof(HUDItem.Execute))]
        private static bool DestroyConfirmedCargo(HUDItem __instance, HUDItemButton ___m_ActiveButton, HUDItemButton ___m_DestroyStackButton)
        {
            if (__instance != _menu)
                return true;

            if (___m_ActiveButton != null && ___m_ActiveButton.action == HUDItem.Action.TakeAll)
            {
                Stand cargo = IsSameCargo() ? _cargo : null;
                Close();
                // The stand action fills available carry space and handles cart sync.
                // The inventory HUD's generic animation path can leave input blocked.
                if (cargo)
                    cargo.OnExecute(TriggerAction.TYPE.TakeAll);
                return false;
            }

            if (IsSameCargo() && ___m_ActiveButton != null && ___m_ActiveButton == ___m_DestroyStackButton &&
                IsConfirmHovered(___m_ActiveButton))
            {
                Stand cargo = _cargo;
                int count = _count;
                Close();
                cargo.RemoveItems(count);
            }
            else if (!Input.GetMouseButton(1))
            {
                Close();
            }
            return false;
        }

        private static bool IsConfirmHovered(HUDItemButton button)
        {
            return button.confirm && button.confirm.gameObject.activeInHierarchy && button.confirm_trans &&
                button.confirm_trans.rect.Contains((Vector2)button.confirm_trans.InverseTransformPoint(Input.mousePosition));
        }

        private static bool IsLoadedCartSlot(SleighStand slot)
        {
            return slot && slot.m_sleighGameObject && !slot.m_elevatorGameObject &&
                slot.m_SleighStandParent != null && !slot.IsMoving() && slot.m_Stand && slot.m_Stand.GetNumitems() > 0;
        }

        private static bool IsSameCargo()
        {
            if (!_cargo || _menu.m_Item != _cargo || _cargo.GetNumitems() != _count)
                return false;

            var slot = _cargo.m_StandParent as SleighStand;
            var player = Player.Get();
            return IsLoadedCartSlot(slot) && slot.m_Stand == _cargo && player &&
                (player.transform.position - _cargo.transform.position).sqrMagnitude <= 25f;
        }

        internal static void Close()
        {
            var menu = _menu;
            var cargo = _cargo;
            if (_confirmButton != null && _confirmButton.confirm)
                _confirmButton.confirm.color = _normalConfirmColor;
            _confirmButton = null;
            _menu = null;
            _cargo = null;
            if (menu && menu.m_Active && menu.m_Item == cargo)
                menu.Deactivate();
        }
    }
}
