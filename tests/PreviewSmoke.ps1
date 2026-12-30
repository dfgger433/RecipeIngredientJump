#Requires -Version 7.2
# Run after dotnet build -c Release -p:SkipDeploy=true. No game process required.
param(
    [string]$GameRoot = "$PSScriptRoot\..\..\..",
    [string]$Plugin = "$PSScriptRoot\..\bin\Release\RecipeIngredientJump.dll"
)

$ErrorActionPreference = 'Stop'
$managed = (Resolve-Path "$GameRoot\CasualtiesUnknown_Data\Managed").Path
$context = [System.Runtime.Loader.AssemblyLoadContext]::new('RecipePreviewTest', $true)
try {
    foreach ($name in 'UnityEngine.CoreModule', 'UnityEngine', 'UnityEngine.InputLegacyModule',
             'UnityEngine.UI', 'UnityEngine.UIModule', 'Unity.TextMeshPro') {
        [void]$context.LoadFromAssemblyPath("$managed\$name.dll")
    }
    $game = $context.LoadFromAssemblyPath("$managed\Assembly-CSharp.dll")
    $mod = $context.LoadFromAssemblyPath((Resolve-Path $Plugin).Path)
    $ns = 'CasualtiesUnknown.RecipeIngredientJump'
    $flags = [Reflection.BindingFlags]'Static,NonPublic'
    $formatter = $mod.GetType("$ns.IngredientText", $true)
    $patch = $mod.GetType("$ns.Patches.IngredientTextPatch", $true)
    $target = $patch.GetMethod('TargetMethod', $flags).Invoke($null, $null)
    if (!$target -or $target -ne $formatter.GetField('Method', $flags).GetValue($null)) {
        throw 'Patch and preview must use the same game method.'
    }

    # Skip Unity constructors; supply just the localization and data used by the formatter.
    $language = $game.GetType('Locale').GetField('currentLang', 'Static,Public,NonPublic')
    $table = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($language.FieldType)
    $names = $table.GetType().GetField('main')
    $names.SetValue($table, [Activator]::CreateInstance($names.FieldType))
    $language.SetValue($null, $table)
    $camera = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($game.GetType('PlayerCamera'))
    $recipe = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($game.GetType('Recipe'))
    $items = $recipe.GetType().GetField('items')
    $items.SetValue($recipe, [Activator]::CreateInstance($items.FieldType))
    $matched = [Activator]::CreateInstance($target.GetParameters()[1].ParameterType)
    $preview = $formatter.GetMethod('ForPreview', $flags)
    if ($preview.Invoke($null, @($camera, $recipe, $matched)) -cne '') { throw 'Expected empty preview.' }
    foreach ($i in 1..2) {
        $item = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($game.GetType('RecipeItem'))
        $item.specific = $true
        $item.specificId = 'rope'
        $recipe.items.Add($item)
        $matched.Add($null)
    }
    $text = $preview.Invoke($null, @($camera, $recipe, $matched))
    if ([regex]::Matches($text, '<sprite index=24>rope').Count -ne 2) {
        throw "Preview must keep both requirements uncondensed: $text"
    }

    # Deliver out-of-order pointer events without needing a Unity canvas.
    $handler = $mod.GetType("$ns.RecipeJumpIconHandler", $true)
    foreach ($event in 'IPointerDownHandler', 'IPointerClickHandler') {
        if (!$handler.GetInterface("UnityEngine.EventSystems.$event")) { throw "Icon is missing $event." }
    }
    $owner = $mod.GetType("$ns.RecipeJumpPreview", $true).GetField('owner', $flags)
    $old = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($handler)
    $current = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($handler)
    $owner.SetValue($null, $current)
    $old.OnPointerExit($null)
    if (![object]::ReferenceEquals($current, $owner.GetValue($null))) { throw 'Stale exit closed current preview.' }
    $current.OnPointerExit($null)
    if ($null -ne $owner.GetValue($null)) { throw 'Current exit did not clear preview.' }
    $owner.SetValue($null, $current)
    $handler.GetMethod('OnDisable', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($current, $null)
    if ($null -ne $owner.GetValue($null)) { throw 'Disabled icon retained preview.' }
    "PASS: $target; empty and repeated ingredients, click interfaces, pointer exit, disable"
} finally {
    $context.Unload()
}
