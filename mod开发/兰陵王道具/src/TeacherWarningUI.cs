using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LanlingStealth
{
    /// <summary>本地玩家是老师时，隐身学生靠近就在屏幕底部闪烁感叹号。</summary>
    public sealed class TeacherWarningUI : MonoBehaviour
    {
        private const float WarningRange = 6f;
        private const float IconSize = 190f;
        private const float TopMargin = 48f;

        private GameObject canvasObject;
        private RawImage warningImage;
        private RectTransform warningRect;

        private void Update()
        {
            Unit local = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.localPlayer
                : null;

            if (!IsInvisibleStudentNear(local))
            {
                if (warningImage != null)
                {
                    warningImage.enabled = false;
                }
                return;
            }

            EnsureUI();
            if (warningImage == null)
            {
                return;
            }

            // 有-无-有地闪烁，不做透明度渐变
            bool visible = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f;
            warningImage.enabled = visible;
            warningImage.color = Color.white;
            warningRect.localScale = Vector3.one;
        }

        private static bool IsInvisibleStudentNear(Unit local)
        {
            if (local == null || !local.isActived || local.IsDead || !local.IsTeacher || local.transform == null)
            {
                return false;
            }
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return false;
            }
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return false;
            }

            Vector3 center = local.Position;
            float rangeSqr = WarningRange * WarningRange;
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit unit = pair.Value;
                if (unit == null || unit == local || !unit.isActived || unit.IsDead || !unit.IsStudent || unit.transform == null)
                {
                    continue;
                }
                if (!LanlingInvisibility.IsInvisible(unit.UID))
                {
                    continue;
                }
                if ((unit.Position - center).sqrMagnitude <= rangeSqr)
                {
                    return true;
                }
            }
            return false;
        }

        private void EnsureUI()
        {
            if (canvasObject != null)
            {
                return;
            }
            Texture2D texture = LanlingAssets.WarningTexture;
            if (texture == null)
            {
                return;
            }

            canvasObject = new GameObject("LanlingWarningCanvas");
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var iconObject = new GameObject("WarningIcon");
            iconObject.transform.SetParent(canvasObject.transform, false);
            warningImage = iconObject.AddComponent<RawImage>();
            warningImage.texture = texture;
            warningImage.raycastTarget = false;

            warningRect = iconObject.GetComponent<RectTransform>();
            warningRect.anchorMin = new Vector2(0.5f, 1f);
            warningRect.anchorMax = new Vector2(0.5f, 1f);
            warningRect.pivot = new Vector2(0.5f, 1f);
            warningRect.anchoredPosition = new Vector2(0f, -TopMargin);
            warningRect.sizeDelta = new Vector2(IconSize, IconSize);
        }
    }
}
