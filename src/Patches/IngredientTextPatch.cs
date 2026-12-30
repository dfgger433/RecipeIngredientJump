using System;
using System.Text;
using HarmonyLib;

namespace CasualtiesUnknown.RecipeIngredientJump.Patches
{
    [HarmonyPatch]
    internal static class IngredientTextPatch
    {
        [HarmonyTargetMethod]
        private static System.Reflection.MethodBase TargetMethod() => IngredientText.Method;

        // 用 __0 按位置取原方法的第一个参数（Recipe recipe），不依赖参数名
        [HarmonyPostfix]
        private static void Postfix(Recipe __0, ref string __result)
        {
            if (!RecipeIngredientJumpPlugin.Enabled.Value) return;
            if (string.IsNullOrEmpty(__result)) return;

            var recipe = __0;
            if (recipe?.items == null || recipe.items.Count == 0) return;

            try
            {
                string[] lines = __result.Split('\n');
                var itemIndexForLine = ResolveLines(recipe, lines);

                var builder = new StringBuilder(__result.Length + lines.Length * 24);
                bool inLink = false;

                for (int i = 0; i < lines.Length; i++)
                {
                    int itemIndex = itemIndexForLine[i];
                    if (itemIndex >= 0)
                    {
                        if (inLink) builder.Append("</link>");
                        builder.Append("<link=\"")
                            .Append(RecipeJumpService.BuildLinkId(recipe, itemIndex))
                            .Append("\">");
                        inLink = true;
                    }

                    builder.Append(lines[i]);
                    if (i < lines.Length - 1) builder.Append('\n');
                }

                if (inLink) builder.Append("</link>");

                __result = builder.ToString();
            }
            catch (Exception e)
            {
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"材料文本添加链接失败: {e}");
            }
        }

        // 关键修复：不再用“第几个标记行 == 第几个材料”的位置推断。
        // 其它 mod（EMI 的剩余材料、QoL 的可用性标记）会把材料行重排、只列出部分行，
        // 位置推断会整体错位，点“废料板”却跳到“废料块”。这里改为按行首显示名匹配
        // recipe.items 里对应材料的显示名，匹配不到才退回位置。
        private static int[] ResolveLines(Recipe recipe, string[] lines)
        {
            var result = new int[lines.Length];
            var used = new bool[recipe.items.Count];
            int next = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                result[i] = -1;
                if (!IsIngredientMarkerLine(lines[i])) continue;

                int index = MatchByName(recipe, lines[i], used);
                if (index < 0)
                {
                    index = TakeNext(used, ref next);
                }
                else if (index >= next)
                {
                    next = index + 1;
                }

                result[i] = index;
                if (index >= 0 && index < used.Length) used[index] = true;
            }

            return result;
        }

        private static int MatchByName(Recipe recipe, string line, bool[] used)
        {
            string name = ExtractLineText(line);
            if (string.IsNullOrEmpty(name)) return -1;

            int best = -1;
            int bestLength = 0;

            for (int i = 0; i < recipe.items.Count; i++)
            {
                if (used[i]) continue;

                int length = RecipeJumpService.NameMatchLength(recipe.items[i], name);
                if (length <= bestLength) continue;

                best = i;
                bestLength = length;
            }

            return best;
        }

        private static int TakeNext(bool[] used, ref int next)
        {
            for (int i = next; i < used.Length; i++)
            {
                if (used[i]) continue;
                next = i + 1;
                return i;
            }

            for (int i = 0; i < used.Length; i++)
            {
                if (!used[i]) return i;
            }

            return -1;
        }

        // 去掉富文本标签与行首的勾叉标记，只留显示名
        private static string ExtractLineText(string line)
        {
            var builder = new StringBuilder(line.Length);
            bool inTag = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '<')
                {
                    inTag = true;
                    continue;
                }
                if (c == '>')
                {
                    inTag = false;
                    continue;
                }
                if (!inTag) builder.Append(c);
            }

            string text = builder.ToString().Trim();
            int start = 0;
            while (start < text.Length && IsMarkerPrefix(text[start])) start++;

            return text.Substring(start).Trim();
        }

        private static bool IsMarkerPrefix(char c)
        {
            return c == '+' || c == '-'
                || c == '✓' || c == '✗' || c == '√' || c == '×'
                || c == '·' || c == ':' || c == '：' || c == ' ';
        }

        private static bool IsIngredientMarkerLine(string line)
        {
            return line.IndexOf("<sprite index=23>", StringComparison.Ordinal) >= 0
                || line.IndexOf("<sprite index=24>", StringComparison.Ordinal) >= 0
                || line.IndexOf("<sprite index=17", StringComparison.Ordinal) >= 0;
        }
    }
}
