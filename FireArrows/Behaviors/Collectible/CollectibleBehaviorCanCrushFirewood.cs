using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace FireArrows.Behaviors.Collectible;

public class CollectibleBehaviorCanCrushFirewood : CollectibleBehavior
{
    public string InteractAnimation { get; private set; } = "interactstatictwohanded";

    public CollectibleBehaviorCanCrushFirewood(CollectibleObject collObj) : base(collObj)
    {
    }

    public override void Initialize(JsonObject properties)
    {
        base.Initialize(properties);
        InteractAnimation = properties["interactAnimation"].AsString("interactstatictwohanded");
    }

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handHandling, ref EnumHandling handling)
    {
        if (byEntity.LeftHandItemSlot.Itemstack is { } stack && stack.Collectible is ItemFirewood)
        {
            byEntity.WatchedAttributes.SetBool("isCrushingFirewood", true);
            byEntity.StartAnimation(InteractAnimation);
            handHandling = EnumHandHandling.PreventDefault;
            handling = EnumHandling.PreventSubsequent;
            return;
        }

        byEntity.WatchedAttributes.SetBool("isCrushingFirewood", false);
        base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handHandling, ref handling);
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandling handling)
    {
        byEntity.StopAnimation(InteractAnimation);
        if (byEntity.WatchedAttributes.GetBool("isCrushingFirewood"))
        {
            handling = EnumHandling.PreventSubsequent;
        }
    }

    public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason, ref EnumHandling handled)
    {
        byEntity.StopAnimation(InteractAnimation);
        handled = EnumHandling.PreventSubsequent;
        return true;
    }

    public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandling handling)
    {
        var world = byEntity.World;
        var leftHandSlot = byEntity.LeftHandItemSlot; 
        if (leftHandSlot.Itemstack?.Collectible is ItemFirewood && byEntity is EntityPlayer)
        {
            handling = EnumHandling.PreventSubsequent;
            if (secondsUsed >= 1.75f)
            {
                var item = world.GetItem(new AssetLocation("firearrows:crushedfirewood"));
                var newStack = new ItemStack(item, 4);
                leftHandSlot.TakeOut(1);
                if (!byEntity.TryGiveItemStack(newStack))
                {
                    world.SpawnItemEntity(newStack, byEntity.Pos.XYZ);
                }
                return false;
            }
            else
            {
                return true;
            }
        }
        return false;
    }
}