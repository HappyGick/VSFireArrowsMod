using FireArrows.Behaviors.Collectible;
using FireArrows.Entities;
using FireArrows.Items;
using FireArrows.Patches;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace FireArrows;

public class FireArrowsModSystem : ModSystem
{
    public Harmony HarmonyInstance
    {
        get;
        private set;
    }

    public override void Start(ICoreAPI api)
    {
        base.Start(api);

        api.RegisterItemClass(Mod.Info.ModID + ".arrow-firearrow", typeof(ItemFireArrow));
        
        api.RegisterEntity(Mod.Info.ModID + ".arrow-firearrow-entity", typeof(EntityFireArrow));
        api.RegisterEntity(Mod.Info.ModID + ".arrow-break-on-block-collide", typeof(EntityBreakOnImpactWithBlocksArrow));
        
        api.RegisterCollectibleBehaviorClass(Mod.Info.ModID + ".cancrushfirewood", typeof(CollectibleBehaviorCanCrushFirewood));
        api.RegisterCollectibleBehaviorClass(Mod.Info.ModID + ".resindousable", typeof(CollectibleBehaviorResinDousable));
        api.RegisterCollectibleBehaviorClass(Mod.Info.ModID + ".fuelfillable", typeof(CollectibleBehaviorCanFillWithFuel));

        api.Logger.Debug("[FireArrows] Loaded base entities");
        api.Logger.Debug("[FireArrows] Finished Start routine");
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        base.StartClientSide(api);
        
        HarmonyInstance = new Harmony(Mod.Info.ModID);
        HarmonyInstance.CreateClassProcessor(typeof(RenderItemParticlesPatch)).Patch();
        //HarmonyInstance.CreateClassProcessor(typeof(BowAppliesArrowStatModifiersPatch)).Patch();

        api.Logger.Notification("[FireArrows] All Harmony patches loaded.");
    }
}
