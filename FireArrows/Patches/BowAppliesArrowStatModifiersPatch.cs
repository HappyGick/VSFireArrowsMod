namespace FireArrows.Patches;

using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

// This adds the necessary functionality to render particles for non-Block items
// when they're on the ground. Very ooga booga caveman to do a Postfix, but
// I'm too lazy and too busy to go ahead and understand IL. I barely know what I'm
// doing already.

[HarmonyPatch(typeof(ItemBow), "OnHeldInteractStop")]
public class BowAppliesArrowStatModifiersPatch
{
    [HarmonyPrefix]
    public static void Prefix(ItemBow __instance, float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        ItemSlot? arrowSlot = CallPrivateMethod<ItemSlot>(__instance, "GetNextArrow", typeof(ItemBow), [ byEntity ]);
        var currentAcc = byEntity.Attributes.GetFloat("aimingAccuracy");
        byEntity.Attributes.SetFloat("prevAimingAccuracy", currentAcc);
        if (arrowSlot != null)
        {
            var arrowAccMod = arrowSlot.Itemstack?.Attributes.GetDouble("accuracy") ?? 0;
            byEntity.Attributes.SetFloat("aimingAccuracy", currentAcc + (float)arrowAccMod);
        }
    }

    [HarmonyPostfix]
    public static void Postfix(ItemBow __instance, float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        byEntity.Attributes.SetFloat("aimingAccuracy", byEntity.Attributes.GetFloat("prevAimingAccuracy"));
    }

    private static T? CallPrivateMethod<T>(object instance, string methodName, Type instanceType, object?[]? arguments = null) where T : class
    {
        MethodInfo? method = instanceType.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        if (method != null)
        {
            T? result = (T?)method.Invoke(instance, arguments);
            return result;
        }
        throw new InvalidOperationException("Can't call method " + methodName + ": it does not exist");
    }
}