using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace FireArrows.Items;

public class ItemFireArrow : ItemArrow, IIgnitable
{
    private bool isExtinct;
    private bool isLit;
    private bool isEmpty;
    private bool changedState = false;
    private int duration;
    public bool IsExtinct => isExtinct;
    public CollectibleObject? ExtinctVariant { get; private set; }
    private WorldInteraction[] interactions = [];
    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);

        if (Variant.ContainsKey("state"))
        {
            AssetLocation loc = CodeWithParts("extinct");
            ExtinctVariant = api.World.GetItem(loc);
            isExtinct = Variant["state"] != "lit";
            isLit = Variant["state"] == "lit";
            isEmpty = Variant["state"] == "empty";
        }

        if (isExtinct)
        {
            interactions = ObjectCacheUtil.GetOrCreate<WorldInteraction[]>(api, "firearrowInteractions", () =>
            {
                List<ItemStack> torchStacks = [];
                foreach (CollectibleObject obj in api.World.Collectibles)
                {
                    if (obj is BlockTorch torch && torch.LastCodePart(1) == "lit")
                    {
                        Console.WriteLine(obj.Code);
                        var stacks = obj.GetHandBookStacks(api as ICoreClientAPI);
                        if (stacks != null)
                        {
                            torchStacks.AddRange(stacks);
                        }
                    }
                }
                
                return [
                    new WorldInteraction()
                    {
                        ActionLangCode = "firearrows:item-firearrow-hotbarhelp",
                        MouseButton = EnumMouseButton.Right,
                        Itemstacks = [.. torchStacks]
                    },
                ];
            });
        }
    }

    public override void OnGroundIdle(EntityItem entityItem)
    {
        if (isLit && entityItem.Swimming && ExtinctVariant != null)
        {
            api.World.PlaySoundAt(new AssetLocation("sounds/effect/extinguish"), entityItem.Pos.X + 0.5, entityItem.Pos.InternalY + 0.75, entityItem.Pos.Z + 0.5, null, false, 16);

            int q = entityItem.Itemstack.StackSize;
            entityItem.Itemstack = new ItemStack(ExtinctVariant)
            {
                StackSize = q
            };
        }
    }

    public override byte[] GetLightHsv(IBlockAccessor blockAccessor, BlockPos pos, ItemStack stack = null)
    {
        var lightHsv = LightHsv.Clone();
        if (stack != null)
        {
            var lightBonus = (byte)stack.Attributes.GetInt("lightLevelBonus");
            byte result = (byte)(lightHsv[2] + lightBonus);
            return [lightHsv[0], lightHsv[1], result];
        }
        return base.GetLightHsv(blockAccessor, pos, stack);
    }

    public override bool CanSmelt(IWorldAccessor world, ISlotProvider cookingSlotsProvider, ItemStack inputStack, ItemStack outputStack)
    {
        // Also a bespoke version of CanSmelt because of course it ALSO doesn't take into consideration
        // attributes!
        CombustibleProperties combustibleProperties = GetCombustibleProperties(world, inputStack, null);
        var itemStack = combustibleProperties?.SmeltedStack?.ResolvedItemstack;
        if (itemStack != null && inputStack.StackSize >= combustibleProperties.SmeltedRatio && combustibleProperties.MeltingPoint > 0 && (combustibleProperties.SmeltingType != EnumSmeltType.Fire || world.Config.GetString("allowOpenFireFiring").ToBool()))
        {
            itemStack.Attributes = inputStack.Attributes.Clone();
            if (outputStack != null)
            {
                return outputStack.Collectible.GetMergableQuantity(outputStack, itemStack, EnumMergePriority.AutoMerge) >= itemStack.StackSize;
            }

            return true;
        }

        return false;
    }

    public override void DoSmelt(IWorldAccessor world, ISlotProvider cookingSlotsProvider, ItemSlot inputSlot, ItemSlot outputSlot)
    {
        // ... so frustrating. Smelting does not conserve itemstack attributes.
        // Just when I thought nothing could go wrong. Here's a bespoke version of
        // the original DoSmelt. Clones input Itemstack Attributes. Yay.
        if (CanSmelt(world, cookingSlotsProvider, inputSlot.Itemstack, outputSlot.Itemstack))
        {
            CombustibleProperties combustibleProperties = inputSlot.Itemstack.Collectible.GetCombustibleProperties(world, inputSlot.Itemstack, null);
            ItemStack itemStack = combustibleProperties.SmeltedStack.ResolvedItemstack.Clone();
            itemStack.Attributes = inputSlot.Itemstack.Attributes.Clone();

            if (outputSlot.Itemstack == null)
            {
                outputSlot.Itemstack = itemStack;
                outputSlot.Itemstack.StackSize = itemStack.StackSize;
            }
            else
            {
                itemStack.StackSize = itemStack.StackSize;
                ItemStackMergeOperation itemStackMergeOperation = new(world, EnumMouseButton.Left, 0, EnumMergePriority.ConfirmedMerge, itemStack.StackSize)
                {
                    SourceSlot = new DummySlot(itemStack),
                    SinkSlot = new DummySlot(outputSlot.Itemstack)
                };
                outputSlot.Itemstack.Collectible.TryMergeStacks(itemStackMergeOperation);
                outputSlot.Itemstack = itemStackMergeOperation.SinkSlot.Itemstack;
            }

            inputSlot.Itemstack.StackSize -= combustibleProperties.SmeltedRatio;
            if (inputSlot.Itemstack.StackSize <= 0)
            {
                inputSlot.Itemstack = null;
            }

            outputSlot.MarkDirty();
        }
    }

#region Held
    public override void OnHeldIdle(ItemSlot slot, EntityAgent byEntity)
    {
        if (slot.Itemstack is not { }) return;

        if (api.World.Side == EnumAppSide.Server && byEntity.Swimming && isLit && ExtinctVariant != null)
        {
            api.World.PlaySoundAt(new AssetLocation("sounds/effect/extinguish"), byEntity.Pos.X + 0.5, byEntity.Pos.InternalY + 0.75, byEntity.Pos.Z + 0.5, null, false, 16);

            int q = slot.Itemstack.StackSize;
            slot.Itemstack = new(ExtinctVariant)
            {
                StackSize = q
            };
            slot.MarkDirty();
            changedState = true;
        }

        if (slot.Itemstack.Collectible != null)
        {
            // Dirty hack to force particle rendering on the client.
            // Yes, this means that the particle properties are defined twice in the .json file.
            // Particles also seem hardcoded for torches, so they don't work in any other way other than
            // to set up the item (shape, config, everything) as if it was a torch.
            if (slot.Itemstack.Collectible.ParticleProperties == null || changedState)
            {
                // my workaround for this bug: https://github.com/anegostudios/VintageStory-Issues/issues/8736
                AdvancedParticleProperties[] pps = slot.Itemstack.Collectible.Attributes["particleProperties"].AsArray<AdvancedParticleProperties>();
                slot.Itemstack.Collectible.ParticleProperties = pps;
                changedState = false;
            }
        }
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
    {   
        return
        [
            .. interactions,
            .. base.GetHeldInteractionHelp(inSlot),
        ];
    }

    private void DisplayDurationDesc(StringBuilder dsc, float duration)
    {
        if (Variant["state"] == "extinct")
        {
            dsc.AppendLine();
            dsc.AppendLine(Lang.Get("firearrows:item-firearrow-unlit-duration", duration));   
        }
        else if (Variant["state"] == "lit")
        {
            dsc.AppendLine();
            dsc.AppendLine(Lang.Get("firearrows:item-firearrow-duration", duration));
        }
    }

    private void DisplayIgnitionAwareDesc(StringBuilder dsc, string baseLangCode, params object[] args)
    {
        if (Variant["state"] == "lit")
        {
            dsc.AppendLine(Lang.Get(baseLangCode, args));   
        }
        else
        {
            dsc.AppendLine(Lang.Get(baseLangCode + "-unlit", args));
        }
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);

        var durationMultiplier = inSlot.Itemstack.Attributes.GetFloat("durationMultiplier", 1);
        float duration = Attributes["firearrows"]["durationSeconds"].AsInt(-1);
        if (duration < 0)
        {
            duration = inSlot.Itemstack.Attributes.GetInt("durationSeconds", 300);
            duration *= durationMultiplier;
        }
        DisplayDurationDesc(dsc, duration);

        var igniteChance = Attributes["igniteChanceOnImpact"].AsFloat(0);
        if (igniteChance > 0)
        {
            dsc.AppendLine();
            var bonusIgniteChance = inSlot.Itemstack.Attributes.GetFloat("bonusIgniteChance", 0);
            if (bonusIgniteChance > 0)
            {
                DisplayIgnitionAwareDesc(dsc, "firearrows:item-firearrow-ignitechance-bonus", Math.Round((igniteChance + bonusIgniteChance) * 100));
            }
            else
            {
                DisplayIgnitionAwareDesc(dsc, "firearrows:item-firearrow-ignitechance", Math.Round(igniteChance * 100));
            }
        }

        dsc.AppendLine();
        if (isExtinct)
        {
            if (!isEmpty)
            {
                dsc.AppendLine(Lang.Get("firearrows:item-firearrow-instructions"));
            }
            else
            {
                dsc.AppendLine(Lang.Get("firearrows:item-firearrow-empty-instructions"));
            }
        }
        else
        {
            dsc.AppendLine(Lang.Get("firearrows:item-firearrow-flavortext"));
        }
    }

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
    {
        var world = byEntity.World;
        if (isExtinct && byEntity.LeftHandItemSlot.Itemstack is { } stack && stack.Collectible is BlockTorch bt && !bt.IsExtinct)
        {
            byEntity.StartAnimation("interactstatictwohanded");
            handling = EnumHandHandling.PreventDefault;
            return;
        }

        if (blockSel?.Position is { } pos && world.BlockAccessor.GetBlock(pos).GetInterface<IIgnitable>(world, pos) is { } ign)
        {
            if (byEntity is EntityPlayer player && !world.Claims.TryAccess(player.Player, pos, EnumBlockAccessFlags.Use))
            {
                return;
            }

            if (isExtinct)
            {
                if (ign.OnTryIgniteStack(byEntity, pos, slot, 0) == EnumIgniteState.Ignitable)
                {
                    byEntity.World.PlaySoundAt(new AssetLocation("sounds/torch-ignite"), byEntity, (byEntity as EntityPlayer)?.Player, false, 16);
                    handling = EnumHandHandling.PreventDefault;
                    return;
                }
            }
        }

        handling = EnumHandHandling.NotHandled;
        base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        byEntity.StopAnimation("interactstatictwohanded");
    }

    public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        if (!isExtinct) return base.OnHeldInteractStep(secondsUsed, slot, byEntity, blockSel, entitySel);

        var world = byEntity.World;

        if (byEntity.LeftHandItemSlot.Itemstack?.Collectible is BlockTorch coll && !coll.IsExtinct)
        {
            return TryIgnite(coll, world, blockSel, entitySel, byEntity, null, slot, secondsUsed);
        }

        if (blockSel?.Position is not { } pos || world.BlockAccessor.GetBlock(pos).GetInterface<IIgnitable>(world, pos) is not { } ign)
        {
            return base.OnHeldInteractStep(secondsUsed, slot, byEntity, blockSel, entitySel);
        }

        if (byEntity is EntityPlayer player && !world.Claims.TryAccess(player.Player, pos, EnumBlockAccessFlags.Use))
        {
            return false;
        }

        return TryIgnite(ign, world, blockSel, entitySel, byEntity, pos, slot, secondsUsed);
    }

    public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
    {
        byEntity.StopAnimation("interactstatictwohanded");
        return base.OnHeldInteractCancel(secondsUsed, slot, byEntity, blockSel, entitySel, cancelReason);
    }
#endregion

#region Ignition
    private bool TryIgnite(IIgnitable ign, IWorldAccessor world, BlockSelection blockSel, EntitySelection entitySel, EntityAgent byEntity, BlockPos? pos, ItemSlot slot, float secondsUsed)
    {
        switch (ign.OnTryIgniteStack(byEntity, pos, slot, secondsUsed))
        {
            case EnumIgniteState.Ignitable:
            {
                if (pos != null)
                {
                    if (world is not IClientWorldAccessor) return true;
                    if (!(secondsUsed > 0.25f) || (int)(30 * secondsUsed) % 2 != 1) return true;

                    Random rand = world.Rand;
                    Vec3d offset = new(rand.NextDouble() * 0.25 - 0.125, rand.NextDouble() * 0.25 - 0.125, rand.NextDouble() * 0.25 - 0.125);

                    Block blockFire = world.GetBlock(new AssetLocation("fire"));
                    AdvancedParticleProperties props = blockFire.ParticleProperties[^1].Clone();
                    props.basePos = pos.ToVec3d().Add(blockSel.HitPosition).Add(offset);
                    props.Quantity.avg = 0.5f;
                    world.SpawnParticles(props);

                    props.Quantity.avg = 0;
                }

                return true;
            }
            case EnumIgniteState.IgniteNow:
            {
                if (world.Side == EnumAppSide.Client) return false;

                var assetLoc = CodeWithParts("lit");
                var item = byEntity.World.GetItem(assetLoc);
                var stack = new ItemStack(item);
                var attrs = slot.Itemstack.Attributes.Clone();
                stack.Attributes = attrs;

                if (slot.StackSize == 1)
                {
                    slot.Itemstack = stack;
                }
                else
                {
                    slot.TakeOut(1);
                    if (!byEntity.TryGiveItemStack(stack))
                    {
                        world.SpawnItemEntity(stack, byEntity.Pos.XYZ);
                    }
                }

                slot.MarkDirty();
                return false;
            }
            default:
                return base.OnHeldInteractStep(secondsUsed, slot, byEntity, blockSel, entitySel);
        }
    }

    public EnumIgniteState OnTryIgniteBlock(EntityAgent byEntity, BlockPos pos, float secondsIgniting)
    {
        return EnumIgniteState.NotIgnitable;
    }

    public void OnTryIgniteBlockOver(EntityAgent byEntity, BlockPos pos, float secondsIgniting, ref EnumHandling handling)
    {
    }

    public EnumIgniteState OnTryIgniteStack(EntityAgent byEntity, BlockPos pos, ItemSlot slot, float secondsIgniting)
    {
        if (!IsExtinct) return secondsIgniting > 2 ? EnumIgniteState.IgniteNow : EnumIgniteState.Ignitable;
        return EnumIgniteState.NotIgnitable;
    }
#endregion
}