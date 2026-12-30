using System;
using System.Collections.Generic;
using System.Reflection;

namespace CasualtiesUnknown.RecipeIngredientJump
{
    // 1.1.0 增加了可选参数 condense。直接调用会把编译时的参数个数写死在 DLL 中。
    internal static class IngredientText
    {
        private const string MethodName = nameof(PlayerCamera.IngredientTextForRecipe);

        internal static readonly MethodInfo Method = typeof(PlayerCamera).GetMethod(MethodName,
            new[] { typeof(Recipe), typeof(List<Item>), typeof(bool) })
            ?? typeof(PlayerCamera).GetMethod(MethodName, new[] { typeof(Recipe), typeof(List<Item>) });

        private static Func<PlayerCamera, Recipe, List<Item>, string> format;

        internal static string ForPreview(PlayerCamera camera, Recipe recipe, List<Item> items)
        {
            if (format == null) format = Bind();
            return format(camera, recipe, items);
        }

        private static Func<PlayerCamera, Recipe, List<Item>, string> Bind()
        {
            if (Method == null) throw new MissingMethodException(typeof(PlayerCamera).FullName, MethodName);
            if (Method.GetParameters().Length == 2)
                return (Func<PlayerCamera, Recipe, List<Item>, string>)Method.CreateDelegate(
                    typeof(Func<PlayerCamera, Recipe, List<Item>, string>));

            var render = (Func<PlayerCamera, Recipe, List<Item>, bool, string>)Method.CreateDelegate(
                typeof(Func<PlayerCamera, Recipe, List<Item>, bool, string>));
            return (camera, recipe, items) => render(camera, recipe, items, false);
        }
    }
}
