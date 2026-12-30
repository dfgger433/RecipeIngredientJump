using UnityEngine;

namespace CasualtiesUnknown.RecipeIngredientJump
{
    // 把跳转延迟到本帧末执行。
    // 原因：制作页的材料文本上有多个 mod 的 IPointerClickHandler（本插件 + QoL Unknown 的
    // “Ingredient Recipe Lookup”）。第一个处理器执行 SelectRecipe 后，游戏会立刻用
    // ForceMeshUpdate 把文本换成新配方的材料列表；第二个处理器仍按同一次点击的屏幕坐标去
    // 解析新文本，就会点到新页面上“那个位置”的另一种材料 —— 表现为点“废料板”跳到“废料块”、
    // 点“柔性玻璃”跳到“生化流体”。延迟一帧应用，可让同一帧里的其它处理器始终读到点击前的文本。
    internal class RecipeJumpDeferred : MonoBehaviour
    {
        private static RecipeJumpDeferred instance;

        private PlayerCamera pendingCamera;
        private Recipe pendingRecipe;
        private int pendingIndex = -1;

        internal static void Queue(PlayerCamera camera, Recipe recipe, int ingredientIndex)
        {
            if (camera == null || recipe?.items == null) return;
            if (ingredientIndex < 0 || ingredientIndex >= recipe.items.Count) return;

            if (instance == null)
            {
                instance = camera.gameObject.GetComponent<RecipeJumpDeferred>();
                if (instance == null)
                    instance = camera.gameObject.AddComponent<RecipeJumpDeferred>();
            }

            instance.pendingCamera = camera;
            instance.pendingRecipe = recipe;
            instance.pendingIndex = ingredientIndex;
        }

        private void LateUpdate()
        {
            if (pendingIndex < 0) return;

            PlayerCamera camera = pendingCamera;
            Recipe recipe = pendingRecipe;
            int index = pendingIndex;

            pendingCamera = null;
            pendingRecipe = null;
            pendingIndex = -1;

            if (camera == null || recipe?.items == null) return;

            RecipeJumpService.JumpToIngredient(camera, recipe, index);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
