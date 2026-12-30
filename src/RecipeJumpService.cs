using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasualtiesUnknown.RecipeIngredientJump
{
    internal static class RecipeJumpService
    {
        internal static Recipe GetSelectedRecipe(PlayerCamera cam)
        {
            if (cam == null || Recipes.recipes == null) return null;

            int index = cam.selectedRecipe;
            if (index < 0 || index >= Recipes.recipes.Count) return null;

            return Recipes.recipes[index];
        }

        // exclude 用于排除“当前正在查看的配方本身”：
        // 性质类需求（如「绷带 性质」）的产出配方里可能包含当前配方（如「消毒绷带」），
        // 若不过滤，排序后可能选中自己，点击后没有任何变化（看起来像无法跳转）。
        internal static List<Recipe> FindCandidates(RecipeItem requirement, Recipe exclude = null)
        {
            var candidates = new List<Recipe>();
            if (requirement == null || Recipes.recipes == null) return candidates;

            if (requirement.specific)
            {
                if (string.IsNullOrEmpty(requirement.specificId)) return candidates;

                AddProducers(candidates, requirement.specificId, requirement.isLiquid, exclude);
                SortCandidates(candidates);

                return candidates;
            }

            if (requirement.quality == null) return candidates;

            string exampleId = FindExampleId(requirement.quality.id);
            if (!string.IsNullOrEmpty(exampleId))
            {
                AddProducers(candidates, exampleId, requirement.isLiquid, exclude);
            }

            foreach (var recipe in Recipes.recipes)
            {
                if (recipe == null || recipe == exclude) continue;
                if (!IsEligible(recipe)) continue;
                if (candidates.Contains(recipe)) continue;
                if (!ResultMeetsQuality(recipe, requirement.quality, requirement.isLiquid)) continue;

                candidates.Add(recipe);
            }

            SortCandidates(candidates);

            return candidates;
        }

        // 候选排序：1) 现在就能制作 2) 缺材料但已拥有其中一部分 3) 一种材料都没有。
        // 同一档内普通配方优先，再按 INT 从低到高。
        private static void SortCandidates(List<Recipe> candidates)
        {
            if (candidates == null || candidates.Count <= 1) return;

            var entries = new List<CandidateEntry>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                entries.Add(new CandidateEntry
                {
                    Recipe = candidates[i],
                    Tier = GetCraftTier(candidates[i])
                });
            }

            entries.Sort(CompareCandidates);

            candidates.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                candidates.Add(entries[i].Recipe);
            }
        }

        private static int CompareCandidates(CandidateEntry left, CandidateEntry right)
        {
            if (left.Tier != right.Tier) return left.Tier.CompareTo(right.Tier);
            if (left.Recipe.isRepair != right.Recipe.isRepair) return left.Recipe.isRepair ? 1 : -1;
            return left.Recipe.INT.CompareTo(right.Recipe.INT);
        }

        // 0 = 可制作；1 = 缺材料但已有部分；2 = 没有任何材料
        private static int GetCraftTier(Recipe recipe)
        {
            if (recipe?.items == null) return 2;
            if (recipe.items.Count == 0) return 0;

            var matched = recipe.GetItemsForRecipeThorough();
            if (matched == null) return 2;

            int have = 0;
            for (int i = 0; i < matched.Count; i++)
            {
                if (matched[i] != null) have++;
            }

            if (have == 0) return 2;
            if (have >= recipe.items.Count) return 0;
            return 1;
        }

        private sealed class CandidateEntry
        {
            public Recipe Recipe;
            public int Tier;
        }

        // 普通配方优先；修理配方（如「电路板修复」）排在后面，
        // 这样只存在修理产出（例如电路板）时点击材料仍能跳转。
        private static void AddProducers(List<Recipe> target, string id, bool isLiquid, Recipe exclude = null)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool repairPass = pass == 1;

                foreach (var recipe in Recipes.recipes)
                {
                    if (recipe == null || recipe == exclude) continue;
                    if (!IsEligible(recipe)) continue;
                    if (recipe.isRepair != repairPass) continue;
                    if (recipe.result.id != id) continue;
                    if (recipe.result.isLiquid != isLiquid) continue;
                    if (target.Contains(recipe)) continue;

                    target.Add(recipe);
                }
            }
        }

        private static bool IsEligible(Recipe recipe)
        {
            if (recipe?.result == null) return false;
            if (!recipe.visible) return false;
            return true;
        }

        private static string FindExampleId(string qualityId)
        {
            if (Recipes.QualityExamples == null) return null;

            foreach (var pair in Recipes.QualityExamples)
            {
                if (pair.Key != null && pair.Key.id == qualityId) return pair.Value;
            }

            return null;
        }

        private static bool ResultMeetsQuality(Recipe recipe, CraftingQuality requirement, bool requirementIsLiquid)
        {
            if (recipe.result.isLiquid != requirementIsLiquid) return false;

            if (requirementIsLiquid)
            {
                if (Liquids.Registry == null) return false;
                if (!Liquids.Registry.TryGetValue(recipe.result.id, out LiquidType liquidType)) return false;
                if (liquidType?.qualities == null) return false;

                float volume = recipe.result.resultCondition;
                if (volume <= 0f) return false;

                for (int i = 0; i < liquidType.qualities.Count; i++)
                {
                    var quality = liquidType.qualities[i];
                    if (quality != null && quality.id == requirement.id &&
                        quality.amount * volume >= requirement.amount)
                    {
                        return true;
                    }
                }

                return false;
            }

            if (Item.GlobalItems == null) return false;
            if (!Item.GlobalItems.TryGetValue(recipe.result.id, out ItemInfo info)) return false;
            if (info?.qualities == null) return false;

            for (int i = 0; i < info.qualities.Count; i++)
            {
                var quality = info.qualities[i];
                if (quality != null && quality.id == requirement.id &&
                    quality.amount >= requirement.amount)
                {
                    return true;
                }
            }

            return false;
        }

        internal static void JumpToIngredient(PlayerCamera cam, int ingredientIndex)
        {
            JumpToIngredient(cam, GetSelectedRecipe(cam), ingredientIndex);
        }

        // source 是“这份材料文本属于哪个配方”：普通制作页是当前配方，置顶配方 HUD 是置顶配方。
        // 用文本自己的配方解析，避免文本与 selectedRecipe 不一致时跳到别的材料上。
        internal static void JumpToIngredient(PlayerCamera cam, Recipe source, int ingredientIndex)
        {
            if (source?.items == null) return;
            if (ingredientIndex < 0 || ingredientIndex >= source.items.Count) return;

            var candidates = FindCandidates(source.items[ingredientIndex], source);
            if (candidates.Count == 0)
            {
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogInfo(
                        $"材料跳转：{Describe(source.items[ingredientIndex])} 没有可跳转的配方（已排除当前配方）");
                return;
            }

            // 同一帧里其它 mod（如 QoL 的 Ingredient Recipe Lookup）也会跳一次；
            // 目标已经选中时不再重复 SelectRecipe，避免“咔哒”响两次、面板重复刷新。
            if (cam != null && cam.selectedRecipe == candidates[0].index)
            {
                if (RecipeIngredientJumpPlugin.DebugLog != null &&
                    RecipeIngredientJumpPlugin.DebugLog.Value &&
                    RecipeIngredientJumpPlugin.Log != null)
                {
                    RecipeIngredientJumpPlugin.Log.LogInfo(
                        $"[Debug] 「{candidates[0].fullName}」已被选中，跳过重复跳转");
                }
                return;
            }

            if (RecipeIngredientJumpPlugin.DebugLog != null && RecipeIngredientJumpPlugin.DebugLog.Value &&
                RecipeIngredientJumpPlugin.Log != null)
            {
                RecipeIngredientJumpPlugin.Log.LogInfo(
                    $"[Debug] 点击材料：配方「{source.fullName}」第 {ingredientIndex + 1} 项" +
                    $" = {Describe(source.items[ingredientIndex])}，候选 {candidates.Count} 个" +
                    $" → 跳转「{candidates[0].fullName}」");
            }

            SelectRecipe(cam, candidates[0]);
        }

        private static string Describe(RecipeItem requirement)
        {
            string name = ExpectedName(requirement);
            if (string.IsNullOrEmpty(name)) name = "?";
            return $"{name}（第 {requirement.specificId ?? "性质"} 项）";
        }

        internal static void SelectRecipe(PlayerCamera cam, Recipe target)
        {
            if (cam == null || target == null) return;

            try
            {
                cam.SelectRecipe(target.index);
            }
            catch (Exception e)
            {
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"跳转配方失败: {e}");
            }
        }

        // ===== 材料标识 =====
        // 链接 id 里携带“配方 + 材料 + 材料标识”，点击时按标识重新定位材料。
        // 这样即使文本里的行顺序被别的 mod 改动过，也不会跳到相邻的材料上。

        internal static string RequirementKey(RecipeItem requirement)
        {
            if (requirement == null) return "?";

            string side = requirement.isLiquid ? "L" : "S";
            if (requirement.specific)
                return Sanitize("s" + side + ":" + (requirement.specificId ?? "?"));

            string qualityId = requirement.quality != null ? requirement.quality.id : "?";
            return Sanitize("q" + side + ":" + qualityId);
        }

        // 与游戏 IngredientTextForRecipe 的显示名保持一致
        internal static string ExpectedName(RecipeItem requirement)
        {
            if (requirement == null) return null;

            if (requirement.specific)
            {
                if (string.IsNullOrEmpty(requirement.specificId)) return null;
                return requirement.isLiquid
                    ? Locale.GetOther(requirement.specificId)
                    : Locale.GetItem(requirement.specificId);
            }

            if (requirement.isLiquid) return Locale.GetOther("craftanyliquid");

            bool tool = requirement.quality != null &&
                        (requirement.quality.id == "hammering" || requirement.quality.id == "cutting");
            return Locale.GetOther(tool ? "craftanytool" : "craftanyitem");
        }

        // 材料在文本里可能的显示名有多个来源（游戏 Locale、ItemInfo.fullName、液体 localeName），
        // 这里返回“该材料显示名与这行文字的最长匹配前缀长度”，0 表示不匹配。
        internal static int NameMatchLength(RecipeItem requirement, string text)
        {
            if (requirement == null || string.IsNullOrEmpty(text)) return 0;

            int best = PrefixLength(ExpectedName(requirement), text);

            string id = requirement.specificId;
            if (!requirement.specific || string.IsNullOrEmpty(id)) return best;

            best = Math.Max(best, PrefixLength(Locale.GetOther(id), text));

            if (!requirement.isLiquid)
            {
                best = Math.Max(best, PrefixLength(Locale.GetItem(id), text));
                if (Item.GlobalItems != null && Item.GlobalItems.TryGetValue(id, out ItemInfo info) &&
                    info != null)
                {
                    best = Math.Max(best, PrefixLength(info.fullName, text));
                }
            }
            else if (Liquids.Registry != null && Liquids.Registry.TryGetValue(id, out LiquidType liquid) &&
                     liquid != null)
            {
                best = Math.Max(best, PrefixLength(Locale.GetOther(liquid.localeName), text));
            }

            return best;
        }

        private static int PrefixLength(string expected, string text)
        {
            if (string.IsNullOrEmpty(expected)) return 0;
            return text.StartsWith(expected, StringComparison.Ordinal) ? expected.Length : 0;
        }

        internal static string BuildLinkId(Recipe recipe, int ingredientIndex)        {
            if (recipe?.items == null) return ingredientIndex.ToString();
            if (ingredientIndex < 0 || ingredientIndex >= recipe.items.Count) return ingredientIndex.ToString();

            return "jr|" + recipe.index + "|" + ingredientIndex + "|" +
                   RequirementKey(recipe.items[ingredientIndex]);
        }

        internal static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "?";

            var chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                          (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-' || c == ':';
                if (!ok) chars[i] = '_';
            }
            return new string(chars);
        }

        internal static Recipe RecipeByIndex(int index)
        {
            if (Recipes.recipes == null) return null;
            if (index < 0 || index >= Recipes.recipes.Count) return null;
            return Recipes.recipes[index];
        }

        // 只解析“链接指向哪个配方的哪一项材料”，不执行跳转（点击处理器在 PointerDown 时用它取快照）
        internal static bool TryResolveLink(
            PlayerCamera cam, string linkId, out Recipe recipe, out int ingredientIndex)
        {
            recipe = null;
            ingredientIndex = -1;
            if (string.IsNullOrEmpty(linkId)) return false;

            int recipeIndex = -1;
            string key = null;

            if (linkId.Length > 6 && linkId.StartsWith("jr|", StringComparison.Ordinal))
            {
                string[] parts = linkId.Split('|');
                if (parts.Length < 4) return false;
                if (!int.TryParse(parts[1], out recipeIndex)) return false;
                if (!int.TryParse(parts[2], out ingredientIndex)) return false;
                key = parts[3];
            }
            else if (!int.TryParse(linkId, out ingredientIndex))
            {
                return false;
            }

            var candidate = RecipeByIndex(recipeIndex);

            if (key != null && (candidate == null || FindByKey(candidate, key) < 0))
            {
                // 配方索引不可信（例如配方表被重建过）：改用标识在当前选中配方里找
                var fallbackRecipe = GetSelectedRecipe(cam);
                int found = FindByKey(fallbackRecipe, key);
                if (found < 0) return false;
                candidate = fallbackRecipe;
                ingredientIndex = found;
            }

            if (candidate == null) candidate = GetSelectedRecipe(cam);
            if (candidate?.items == null) return false;

            if (key != null)
            {
                bool indexOk = ingredientIndex >= 0 && ingredientIndex < candidate.items.Count &&
                               RequirementKey(candidate.items[ingredientIndex]) == key;
                if (!indexOk)
                {
                    int found = FindByKey(candidate, key);
                    if (found < 0) return false;

                    if (RecipeIngredientJumpPlugin.DebugLog != null &&
                        RecipeIngredientJumpPlugin.DebugLog.Value &&
                        RecipeIngredientJumpPlugin.Log != null)
                    {
                        RecipeIngredientJumpPlugin.Log.LogInfo(
                            $"[Debug] 链接 {linkId} 位置与实际材料不符，已按标识改定位到第 {found + 1} 项");
                    }

                    ingredientIndex = found;
                }
            }

            if (ingredientIndex < 0 || ingredientIndex >= candidate.items.Count) return false;

            recipe = candidate;
            return true;
        }

        // 返回 true 表示这次点击已经被处理（无论有没有跳成功），避免再走文本兜底逻辑
        internal static bool TryJumpByLinkId(PlayerCamera cam, string linkId)
        {
            if (!TryResolveLink(cam, linkId, out Recipe recipe, out int ingredientIndex)) return false;

            JumpToIngredient(cam, recipe, ingredientIndex);
            return true;
        }

        private static int FindByKey(Recipe recipe, string key)
        {
            if (recipe?.items == null || string.IsNullOrEmpty(key)) return -1;

            for (int i = 0; i < recipe.items.Count; i++)
            {
                if (RequirementKey(recipe.items[i]) == key) return i;
            }
            return -1;
        }

        // 文本属于哪个配方：置顶配方 HUD 用置顶配方，制作页用当前选中配方
        internal static Recipe RecipeForText(TMPro.TMP_Text text, PlayerCamera cam)
        {
            if (text == null || cam == null) return null;

            if (cam.pinRecipeText != null && ReferenceEquals(text, cam.pinRecipeText))
            {
                if (cam.pinnedRecipe.HasValue) return RecipeByIndex(cam.pinnedRecipe.Value);
                return null;
            }

            return GetSelectedRecipe(cam);
        }

        // 置顶配方 HUD 与制作页材料文本可能共用同一个文本对象，
        // 显示内容可能是另一个配方，所以还要给出“另一个候选配方”用来比对匹配度。
        internal static Recipe AlternateRecipe(TMPro.TMP_Text text, PlayerCamera cam)
        {
            if (text == null || cam == null) return null;

            bool isPinText = cam.pinRecipeText != null && ReferenceEquals(text, cam.pinRecipeText);
            if (isPinText) return GetSelectedRecipe(cam);

            if (!cam.pinnedRecipe.HasValue) return null;
            return RecipeByIndex(cam.pinnedRecipe.Value);
        }

        // 把点中的那一行文字与配方的材料显示名做最长前缀匹配
        internal static int MatchLineToItem(Recipe recipe, string lineText)
        {
            return MatchLineToItem(recipe, lineText, out _);
        }

        internal static int MatchLineToItem(Recipe recipe, string lineText, out int matchLength)
        {
            matchLength = 0;
            if (recipe?.items == null || string.IsNullOrEmpty(lineText)) return -1;

            string name = StripLeadingMarkers(lineText);
            if (string.IsNullOrEmpty(name)) return -1;

            int best = -1;

            for (int i = 0; i < recipe.items.Count; i++)
            {
                int length = NameMatchLength(recipe.items[i], name);
                if (length <= matchLength) continue;
                best = i;
                matchLength = length;
            }

            return best;
        }

        internal static string StripLeadingMarkers(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            var builder = new System.Text.StringBuilder(text.Length);
            bool inTag = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (!inTag) builder.Append(c);
            }

            string clean = builder.ToString().Trim();
            int start = 0;
            while (start < clean.Length && IsMarkerPrefix(clean[start])) start++;
            return clean.Substring(start).Trim();
        }

        private static bool IsMarkerPrefix(char c)
        {
            return c == '+' || c == '-'
                || c == '✓' || c == '✗' || c == '√' || c == '×'
                || c == '·' || c == ':' || c == '：' || c == ' ';
        }

        // 取点中字符所在的整行文字（跳过 sprite 元素）
        internal static string GetLineText(TMPro.TMP_TextInfo info, int characterIndex)
        {
            if (info?.characterInfo == null) return string.Empty;
            if (characterIndex < 0 || characterIndex >= info.characterCount) return string.Empty;

            int lineNumber = info.characterInfo[characterIndex].lineNumber;
            if (lineNumber < 0 || lineNumber >= info.lineCount) return string.Empty;

            var line = info.lineInfo[lineNumber];
            int first = Mathf.Max(0, line.firstCharacterIndex);
            int last = Mathf.Min(line.lastCharacterIndex, info.characterCount - 1);

            var builder = new System.Text.StringBuilder();
            for (int i = first; i <= last; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible) continue;
                if (character.elementType == TMP_TextElementType.Sprite) continue;
                builder.Append(character.character);
            }

            return builder.ToString();
        }
    }
}
