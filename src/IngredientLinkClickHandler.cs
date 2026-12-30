using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknown.RecipeIngredientJump
{
    // 制作页材料文本 / 置顶配方 HUD 的点击跳转。
    //
    // 关键点：
    // 1) 在 PointerDown 时就把“点到的是哪个配方的第几项材料”解析好。因为同一帧里别的 mod
    //    也可能挂 IPointerClickHandler，它们一旦先跳转，文本就会被刷成新配方的列表，此时再按
    //    屏幕坐标解析就会落到另一种材料上。
    // 2) 真正跳转延迟到帧末（RecipeJumpDeferred），保证同一帧的其它处理器读到的仍是旧文本。
    public class IngredientLinkClickHandler : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        private bool captured;
        private Recipe capturedRecipe;
        private int capturedIndex = -1;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

            try
            {
                Capture(eventData);
            }
            catch (Exception e)
            {
                Clear();
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"材料按下解析失败: {e}");
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

            try
            {
                if (!captured) Capture(eventData);
                if (!captured || capturedRecipe?.items == null) return;
                if (capturedIndex < 0 || capturedIndex >= capturedRecipe.items.Count) return;

                RecipeJumpDeferred.Queue(PlayerCamera.main, capturedRecipe, capturedIndex);
            }
            catch (Exception e)
            {
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"材料点击跳转失败: {e}");
            }
            finally
            {
                Clear();
            }
        }

        private void Capture(PointerEventData eventData)
        {
            Clear();
            if (eventData == null) return;

            var text = GetComponent<TMP_Text>();
            if (text == null || text.textInfo == null) return;

            var cam = PlayerCamera.main;
            if (cam == null) return;

            // PointerDown 阶段的 pressEventCamera 可能还没填好，直接从画布取更稳
            Camera eventCamera = ResolveEventCamera(text);

            // 1) 我们注入的链接：id 里带配方与材料标识
            int linkIndex = TMP_TextUtilities.FindIntersectingLink(
                text, eventData.position, eventCamera);
            if (linkIndex >= 0 && text.textInfo.linkInfo != null)
            {
                string linkId = text.textInfo.linkInfo[linkIndex].GetLinkID();
                if (RecipeJumpService.TryResolveLink(cam, linkId, out Recipe recipe, out int index))
                {
                    capturedRecipe = recipe;
                    capturedIndex = index;
                    captured = true;
                    return;
                }
            }

            // 2) 兜底：文本被其它 mod 重写过（例如 EMI 的“剩余材料”列表）时没有链接，
            //    按点中那一行的文字匹配材料。
            var primary = RecipeJumpService.RecipeForText(text, cam);
            var alternate = RecipeJumpService.AlternateRecipe(text, cam);

            int characterIndex = TMP_TextUtilities.FindIntersectingCharacter(
                text, eventData.position, eventCamera, true);
            if (characterIndex < 0) return;

            string lineText = RecipeJumpService.GetLineText(text.textInfo, characterIndex);
            if (string.IsNullOrEmpty(lineText)) return;

            int ingredientIndex = -1;
            int matchLength = 0;
            if (primary?.items != null)
                ingredientIndex = RecipeJumpService.MatchLineToItem(primary, lineText, out matchLength);

            if (alternate?.items != null && alternate != primary)
            {
                int alternateIndex = RecipeJumpService.MatchLineToItem(
                    alternate, lineText, out int alternateLength);
                if (alternateIndex >= 0 && alternateLength > matchLength)
                {
                    primary = alternate;
                    ingredientIndex = alternateIndex;
                    matchLength = alternateLength;
                }
            }

            if (primary?.items == null || ingredientIndex < 0) return;

            if (RecipeIngredientJumpPlugin.DebugLog != null && RecipeIngredientJumpPlugin.DebugLog.Value &&
                RecipeIngredientJumpPlugin.Log != null)
            {
                RecipeIngredientJumpPlugin.Log.LogInfo(
                    $"[Debug] 文本无链接，按行文字匹配：「{lineText}」→「{primary.fullName}」第 {ingredientIndex + 1} 项");
            }

            capturedRecipe = primary;
            capturedIndex = ingredientIndex;
            captured = true;
        }

        private static Camera ResolveEventCamera(TMP_Text text)
        {
            var canvas = text != null ? text.canvas : null;
            if (canvas == null) return null;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return canvas.worldCamera;
        }

        private void Clear()
        {
            captured = false;
            capturedRecipe = null;
            capturedIndex = -1;
        }
    }
}
