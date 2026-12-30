using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknown.RecipeIngredientJump.Patches
{
    [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.RefreshCurrentlySelectedRecipe))]
    internal static class SelectedRecipePatch
    {
        private const float IconSize = 20f;
        private const float IconStartOffset = 14f;
        private const float IconSpacing = 24f;
        private const float IconYOffset = 20f;

        // 同页刷新保留命中对象，避免销毁后鼠标不动就收不到新的 PointerEnter。
        private static Dictionary<(int source, int item, int target), GameObject> icons = new();
        private static Dictionary<(int source, int item, int target), GameObject> refreshed = new();

        [HarmonyPostfix]
        private static void Postfix(PlayerCamera __instance)
        {
            try
            {
                RecipeUsesUi.OnSelectedRecipeRefreshed(__instance);
                if (!RecipeIngredientJumpPlugin.Enabled.Value) return;
                if (__instance == null || __instance.craftingPanel == null) return;

                var text = GetIngredientText(__instance);
                if (text == null) return;

                if (text.GetComponent<IngredientLinkClickHandler>() == null)
                    text.gameObject.AddComponent<IngredientLinkClickHandler>();
                text.raycastTarget = true;

                // 置顶配方 HUD 也显示材料列表（EMI 会把它改写成“剩余材料”），
                // 一并挂上点击处理，点击那里的材料同样能跳转。
                AttachPinTextHandler(__instance);

                if (!RecipeIngredientJumpPlugin.ShowMultiRecipeIcons.Value) return;

                var recipe = RecipeJumpService.GetSelectedRecipe(__instance);
                if (recipe?.items == null || recipe.items.Count == 0) return;

                BuildMultiRecipeIcons(text, recipe);
            }
            catch (Exception e)
            {
                DestroyIcons();
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"构建材料跳转图标失败: {e}");
            }
            finally
            {
                // 剩下的是已满足、已被筛掉或属于上一个页面的候选。
                ClearIcons(icons);
                (icons, refreshed) = (refreshed, icons);
                RecipeJumpPreview.Refresh();
            }
        }

        internal static void DestroyIcons()
        {
            ClearIcons(icons);
            ClearIcons(refreshed);
        }

        private static void ClearIcons(Dictionary<(int, int, int), GameObject> entries)
        {
            foreach (var icon in entries.Values)
            {
                if (icon == null) continue;
                icon.SetActive(false);
                UnityEngine.Object.Destroy(icon);
            }
            entries.Clear();
        }

        private static TextMeshProUGUI GetIngredientText(PlayerCamera cam)
        {
            Transform panel = cam.craftingPanel.transform;
            if (panel.childCount <= 8) return null;
            return panel.GetChild(8).GetComponent<TextMeshProUGUI>();
        }

        // 置顶配方 HUD 可能和材料文本是同一个对象，也可能不是。
        // 这里只挂处理器，不主动打开 raycastTarget，避免遮住制作页左侧的配方列表点击。
        private static void AttachPinTextHandler(PlayerCamera cam)
        {
            var pin = cam.pinRecipeText;
            if (pin == null) return;
            if (pin.GetComponent<IngredientLinkClickHandler>() == null)
                pin.gameObject.AddComponent<IngredientLinkClickHandler>();
        }

        private static void BuildMultiRecipeIcons(TextMeshProUGUI text, Recipe recipe)
        {
            var info = text.textInfo;
            if (info == null || info.characterInfo == null) return;

            var items = recipe.GetItemsForRecipeThorough();
            bool hideSatisfied = RecipeIngredientJumpPlugin.HideCandidatesWhenSatisfied.Value;

            int ingredientIndex = 0;
            for (int c = 0; c < info.characterCount; c++)
            {
                if (ingredientIndex >= recipe.items.Count) break;

                var character = info.characterInfo[c];
                if (!character.isVisible) continue;
                if (character.elementType != TMP_TextElementType.Sprite) continue;
                if (!IsIngredientMarker(character.spriteIndex)) continue;

                int index = ResolveIngredient(info, c, recipe, ingredientIndex);
                var requirement = recipe.items[index];
                ingredientIndex++;

                if (requirement == null) continue;

                if (hideSatisfied && items != null && index < items.Count && items[index] != null)
                    continue;

                var candidates = RecipeJumpService.FindCandidates(requirement, recipe);
                if (candidates.Count < 2) continue;

                Vector2 lineEnd = FindLineEnd(info, character.lineNumber);
                for (int k = 0; k < candidates.Count; k++)
                {
                    UpdateIcon(text, recipe.index, index, candidates[k], lineEnd, k);
                }
            }
        }

        private static int ResolveIngredient(TMP_TextInfo info, int character, Recipe recipe, int fallback)
        {
            for (int i = 0; i < info.linkCount; i++)
            {
                var link = info.linkInfo[i];
                int start = link.linkTextfirstCharacterIndex;
                if (character < start || character >= start + link.linkTextLength) continue;
                string id = link.GetLinkID();
                if (id.StartsWith("jr|", StringComparison.Ordinal) &&
                    RecipeJumpService.TryResolveLink(PlayerCamera.main, id, out var source, out int index) &&
                    source == recipe) return index;
            }
            return fallback;
        }

        private static bool IsIngredientMarker(int spriteIndex)
        {
            return spriteIndex == 17 || spriteIndex == 23 || spriteIndex == 24;
        }

        private static Vector2 FindLineEnd(TMP_TextInfo info, int lineNumber)
        {
            if (lineNumber < 0 || lineNumber >= info.lineCount) return Vector2.zero;

            var line = info.lineInfo[lineNumber];
            int first = Mathf.Max(0, line.firstCharacterIndex);
            int last = Mathf.Min(line.lastCharacterIndex, info.characterCount - 1);

            float maxX = float.MinValue;
            float topY = 0f;
            bool found = false;

            for (int c = first; c <= last; c++)
            {
                var character = info.characterInfo[c];
                if (!character.isVisible) continue;

                if (!found)
                {
                    topY = character.topLeft.y;
                    found = true;
                }
                if (character.topRight.x > maxX) maxX = character.topRight.x;
            }

            return found ? new Vector2(maxX, topY) : Vector2.zero;
        }

        private static void UpdateIcon(TextMeshProUGUI text, int source, int item, Recipe recipe,
            Vector2 lineEnd, int order)
        {
            var key = (source, item, recipe.index);
            if (refreshed.ContainsKey(key)) return;
            var sprite = recipe.resultSprite;
            if (sprite.Item1 == null) return;

            if (icons.TryGetValue(key, out var icon) && icon != null && icon.transform.parent == text.transform)
                icons.Remove(key);
            else
                icon = Utils.Create("Special/RecipeItemPreview", text.transform);

            if (icon == null) return;
            refreshed.Add(key, icon);
            var rect = icon.GetComponent<RectTransform>();
            var image = icon.transform.childCount > 0 ? icon.transform.GetChild(0).GetComponent<Image>() : null;
            if (rect == null || image == null)
            {
                refreshed.Remove(key);
                icon.SetActive(false);
                UnityEngine.Object.Destroy(icon);
                return;
            }

            rect.anchoredPosition = new Vector2(
                lineEnd.x + IconStartOffset + order * IconSpacing,
                lineEnd.y - IconYOffset);
            image.sprite = sprite.Item1;
            image.color = sprite.Item2;
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = PlayerCamera.ImageSizeDelta(sprite.Item1.texture, 4f, IconSize);

            // 1.1.0 的预制体根节点是底图；子图按物品长宽比缩放，不能只靠它接收悬停。
            var background = icon.GetComponent<Image>();
            if (background != null) background.raycastTarget = true;
            image.raycastTarget = true;
            var click = icon.GetComponent<RecipeJumpIconHandler>();
            if (click == null) click = icon.AddComponent<RecipeJumpIconHandler>();
            click.recipeIndex = recipe.index;
        }
    }
}
