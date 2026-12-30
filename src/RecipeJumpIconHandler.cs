using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknown.RecipeIngredientJump
{
    /// <summary>Handles preview ownership and selection for a candidate icon.</summary>
    public class RecipeJumpIconHandler : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>Index of the candidate in the game's recipe list.</summary>
        public int recipeIndex = -1;

        /// <summary>Shows the preview for this icon.</summary>
        /// <param name="eventData">Pointer that entered the icon.</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            RecipeJumpPreview.Show(this);
        }

        /// <summary>Closes only the preview owned by this icon.</summary>
        /// <param name="eventData">Pointer that left the icon.</param>
        public void OnPointerExit(PointerEventData eventData)
        {
            RecipeJumpPreview.HideFor(this);
        }

        private void OnDisable() => RecipeJumpPreview.HideFor(this);

        /// <summary>Keep the press on the icon instead of the parent ingredient row.</summary>
        /// <param name="eventData">Press received by the icon.</param>
        public void OnPointerDown(PointerEventData eventData)
        {
            // Unity chooses the press target by interface; wait for the matching click to jump.
        }

        /// <summary>Closes the preview and selects the candidate recipe.</summary>
        /// <param name="eventData">Click received by the icon.</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            try
            {
                RecipeJumpPreview.HideFor(this);

                if (Recipes.recipes == null) return;
                if (recipeIndex < 0 || recipeIndex >= Recipes.recipes.Count) return;

                var cam = PlayerCamera.main;
                if (cam == null) return;

                RecipeJumpService.SelectRecipe(cam, Recipes.recipes[recipeIndex]);
            }
            catch (Exception e)
            {
                if (RecipeIngredientJumpPlugin.Log != null)
                    RecipeIngredientJumpPlugin.Log.LogError($"配方图标点击失败: {e}");
            }
        }
    }
}
