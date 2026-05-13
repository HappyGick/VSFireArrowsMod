using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace FireArrows.Behaviors.Collectible;

public class CollectibleBehaviorResinDousable(CollectibleObject collObj) : CollectibleBehavior(collObj)
{
    public TagSet resinTags = TagSet.Empty;
    private string[] _resinTagsArr = [];
    private bool _canApplyResin = true;

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        api.CollectibleTagRegistry.TryCreateTagSetAndLogIssues(out resinTags, _resinTagsArr);
    }

    public override void Initialize(JsonObject properties)
    {
        var resinTagsAttr = properties["tags"].AsArray<string>();
        var nonNullResinTagsAttr = from tag in resinTagsAttr where tag != null select tag;
        if (nonNullResinTagsAttr != null)
        {
            _resinTagsArr = [.. nonNullResinTagsAttr];
        }

        var applyResinAttr = properties["canApply"].AsBool(true);
        _canApplyResin = applyResinAttr;
        base.Initialize(properties);
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);

        var hasResinAttribute = inSlot.Itemstack.Attributes.GetBool("hasAppliedResin");
        if (hasResinAttribute)
        {
            dsc.AppendLine();
            dsc.AppendLine(Lang.Get("firearrows:item-firearrow-resin"));
            dsc.AppendLine();
        }
    }

    public override int GetMergableQuantity(ItemStack sinkStack, ItemStack sourceStack, EnumMergePriority priority, ref EnumHandling handling)
    {
        handling = EnumHandling.Handled;
        if (priority == EnumMergePriority.DirectMerge)
        {
            if (_canApplyResin && sourceStack.Collectible.Tags.Overlaps(resinTags) == true)
            {
                handling = EnumHandling.PreventSubsequent;
                return !sinkStack.Attributes.GetBool("hasAppliedResin") ? sourceStack.StackSize : 0;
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
            var fireArrowAttrs = sourceStack.ItemAttributes["firearrows"];
            
            if (fireArrowAttrs == null || !_canApplyResin)
            {
                base.TryMergeStacks(op, ref handling);
                return;
            }

            if (sinkStack?.Attributes.GetBool("hasAppliedResin") == false && sourceStack.Collectible.Tags.Overlaps(resinTags))
            {
                op.RequestedQuantity = op.CtrlDown ? sourceStack.StackSize : 1;

                var lightLevelBonus = fireArrowAttrs["lightLevelBonus"].AsInt();
                var gravityMultiplier = fireArrowAttrs["gravityMultiplier"].AsFloat();

                if (sinkStack.StackSize == 1 || (op.CtrlDown && sinkStack.StackSize <= sourceStack.StackSize))
                {
                    if (op.CtrlDown) op.RequestedQuantity = sinkStack.StackSize;
                    sinkStack.Attributes.SetInt("lightLevelBonus", lightLevelBonus);
                    sinkStack.Attributes.SetFloat("gravityMultiplier", gravityMultiplier);
                    sinkStack.Attributes.SetBool("hasAppliedResin", true);
                }
                else
                {
                    var stackToGive = op.SinkSlot.TakeOut(op.RequestedQuantity);
                    stackToGive.Attributes.SetInt("lightLevelBonus", lightLevelBonus);
                    stackToGive.Attributes.SetFloat("gravityMultiplier", gravityMultiplier);
                    stackToGive.Attributes.SetBool("hasAppliedResin", true);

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