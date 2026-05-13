using System;
using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace FireArrows.Behaviors.Collectible;

public class CollectibleBehaviorCanFillWithFuel(CollectibleObject collObj) : CollectibleBehavior(collObj)
{
    public TagSet fuelTags = TagSet.Empty;
    public TagSet baseFuelTags = TagSet.Empty;
    private string[] _fuelTagsArr = [];
    private string[] _baseFuelTagsArr = [];
    private bool _canApplyFuel = true;
    private string filledVariantType = "";
    private string filledVariantName = "";

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        api.CollectibleTagRegistry.TryCreateTagSetAndLogIssues(out fuelTags, _fuelTagsArr);
        api.CollectibleTagRegistry.TryCreateTagSetAndLogIssues(out baseFuelTags, _baseFuelTagsArr);
    }

    public override void Initialize(JsonObject properties)
    {
        var fuelTagsAttr = properties["tags"].AsArray<string>();
        var nonNullFuelTagsAttr = from tag in fuelTagsAttr where tag != null select tag;
        if (nonNullFuelTagsAttr != null)
        {
            _fuelTagsArr = [.. nonNullFuelTagsAttr];
        }

        var baseFuelTagsAttr = properties["baseFuelTags"].AsArray<string>();
        var nonNullbaseFuelTagsAttr = from tag in baseFuelTagsAttr where tag != null select tag;
        if (nonNullbaseFuelTagsAttr != null)
        {
            _baseFuelTagsArr = [.. nonNullbaseFuelTagsAttr];
        }

        var applyFuelAttr = properties["canApply"].AsBool(true);
        _canApplyFuel = applyFuelAttr;

        filledVariantType = properties["filledVariant"]["type"].AsString("");
        filledVariantName = properties["filledVariant"]["name"].AsString("");
        base.Initialize(properties);
    }

    public override int GetMergableQuantity(ItemStack sinkStack, ItemStack sourceStack, EnumMergePriority priority, ref EnumHandling handling)
    {
        handling = EnumHandling.Handled;
        if (priority == EnumMergePriority.DirectMerge)
        {
            if (
                _canApplyFuel &&
                (sourceStack.Collectible.Tags.Overlaps(fuelTags) == true ||
                (
                    sinkStack.ItemAttributes["firearrows"]["hasFuel"].AsBool() == false &&
                    sourceStack.Collectible.Tags.Overlaps(baseFuelTags) == true
                ))
            )
            {
                handling = EnumHandling.PreventSubsequent;
                return sourceStack.StackSize;
            }
        }
        return base.GetMergableQuantity(sinkStack, sourceStack, priority, ref handling);
    }

    public override void TryMergeStacks(ItemStackMergeOperation op, ref EnumHandling handling)
    {
        handling = EnumHandling.Handled;

        if (op.CurrentPriority == EnumMergePriority.DirectMerge)
        {
            var sourceStack = op.SourceSlot.Itemstack;
            var sinkStack = op.SinkSlot.Itemstack;
            var fireArrowAttrs = sourceStack?.ItemAttributes["firearrows"];
            
            if (fireArrowAttrs == null || !_canApplyFuel || sourceStack == null)
            {
                base.TryMergeStacks(op, ref handling);
                return;
            }

            if (sourceStack.Collectible.Tags.Overlaps(fuelTags) || sourceStack.Collectible.Tags.Overlaps(baseFuelTags))
            {
                op.RequestedQuantity = op.CtrlDown ? sourceStack.StackSize : 1;

                var initialDurationSeconds = fireArrowAttrs["initialDurationSeconds"].AsInt();
                var durationMultiplier = fireArrowAttrs["durationMultiplier"].AsFloat();
                var bonusIgniteChance = fireArrowAttrs["bonusIgniteChance"].AsFloat();
                var lightLevelBonus = fireArrowAttrs["lightLevelBonus"].AsInt();

                if (sinkStack.StackSize == 1 || (op.CtrlDown && sinkStack.StackSize <= sourceStack.StackSize))
                {
                    if (op.CtrlDown) op.RequestedQuantity = sinkStack.StackSize;
                    if (sinkStack.ItemAttributes["firearrows"]["hasFuel"].AsBool() == false)
                    {
                        var filledVariant = sinkStack.Collectible.CodeWithVariant(filledVariantType, filledVariantName);
                        var newStack = new ItemStack(op.World.GetItem(filledVariant), sinkStack.StackSize);
                        sinkStack.Attributes.SetInt("durationSeconds", initialDurationSeconds);
                        sinkStack.Attributes.SetFloat("bonusIgniteChance", bonusIgniteChance);
                        sinkStack.Attributes.SetInt("lightLevelBonus", lightLevelBonus);
                        newStack.Attributes = sinkStack.Attributes.Clone();
                        op.SinkSlot.Itemstack = newStack;
                    }
                    else
                    {
                        float oldMultiplier = sinkStack.Attributes.GetFloat("durationMultiplier", 1);
                        sinkStack.Attributes.SetFloat("durationMultiplier", (float)Math.Round(durationMultiplier * oldMultiplier, 2));
                    }
                }
                else
                {
                    var stackToGive = op.SinkSlot.TakeOut(op.RequestedQuantity);
                    if (sinkStack.ItemAttributes["firearrows"]["hasFuel"].AsBool() == false)
                    {
                        var filledVariant = stackToGive.Collectible.CodeWithVariant(filledVariantType, filledVariantName);
                        var newStack = new ItemStack(op.World.GetItem(filledVariant), stackToGive.StackSize);
                        stackToGive.Attributes.SetInt("durationSeconds", initialDurationSeconds);
                        stackToGive.Attributes.SetFloat("bonusIgniteChance", bonusIgniteChance);
                        stackToGive.Attributes.SetFloat("lightLevelBonus", bonusIgniteChance);
                        newStack.Attributes = stackToGive.Attributes.Clone();
                        stackToGive = newStack;
                    }
                    else
                    {
                        float oldMultiplier = stackToGive.Attributes.GetFloat("durationMultiplier", 1);
                        stackToGive.Attributes.SetFloat("durationMultiplier", (float)Math.Round(durationMultiplier * oldMultiplier, 2));
                    }

                    if (!op.ActingPlayer.Entity.TryGiveItemStack(stackToGive))
                    {
                        op.World.SpawnItemEntity(stackToGive, op.ActingPlayer.Entity.Pos.XYZ);
                    }
                }

                op.SourceSlot.TakeOut(op.RequestedQuantity);

                op.SourceSlot.MarkDirty();
                op.SinkSlot.MarkDirty();
                return;
            }
        }
        base.TryMergeStacks(op, ref handling);
    }
}