using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using FireArrows.Extensions;
using Vintagestory.API.Server;
using Vintagestory.API.Client;

namespace FireArrows.Entities;

public class EntityFireArrow : EntityBreakOnImpactWithBlocksArrow
{
    private float accDt = 0;

    private byte lightLevelBonus = 0;

    AdvancedParticleProperties[] ParticleProperties = [];

    public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
    {
        base.Initialize(properties, api, InChunkIndex3d);

        LoadArrowProperties();

        byte[] hsv = properties.Attributes["lightHsv"].AsArray<byte>([0, 0, 0]);
        if (hsv[2] > 0) hsv[2] += lightLevelBonus;
        LightHsv = hsv;
        ParticleProperties = properties.Attributes["particleProperties"].AsArray<AdvancedParticleProperties>();
        float additionalGravity = (float)ProjectileStack.Attributes.GetDouble("gravity", 1f);
        var behaviorPassivePhysics = GetBehavior<EntityBehaviorPassivePhysics>();
        behaviorPassivePhysics?.GravityPerSecond *= additionalGravity;
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);

        if (RenderParticles(Pos.XYZ, World, accDt))
        {
            accDt = 0;
        }
        else
        {
            accDt += dt;
        }

        if (Swimming && Code.EndVariant() == "lit" && World.Side == EnumAppSide.Server)
        {
            LightHsv = [];
            ParticleProperties = [];
            if (Properties.Variant["material"] != "crude")
            {
                AssetLocation newCode = this.CodeWithVariantEntity("state", "extinct");
                EntityProperties type = World.GetEntityType(newCode);
                
                Entity newEntity = World.Api.ClassRegistry.CreateEntity(type);
                var entityarrow = newEntity as IProjectile;

                var assetLoc = ProjectileStack.Collectible.CodeWithVariant("state", "extinct");
                var item = World.GetItem(assetLoc);
                var stack = new ItemStack(item, ProjectileStack.StackSize);

                entityarrow.FiredBy = FiredBy;
                entityarrow.Damage = Damage;
                entityarrow.DamageTier = DamageTier;
                entityarrow.ProjectileStack = stack;
                entityarrow.DropOnImpactChance = DropOnImpactChance;
                entityarrow.IgnoreInvFrames = IgnoreInvFrames;
                entityarrow.WeaponStack = stack;
                entityarrow.DamageStackOnImpact = DamageStackOnImpact;
                entityarrow.Weight = Weight;
                
                newEntity.Pos.SetFrom(Pos);
                newEntity.World = World;
                entityarrow.PreInitialize();

                newEntity.Attributes = Attributes.Clone();
                World.SpawnEntity(newEntity);
            }
            
            Api.World.PlaySoundAt(new AssetLocation("sounds/effect/extinguish"), Pos.X + 0.5, Pos.InternalY + 0.75, Pos.Z + 0.5, null, false, 16);
            Die();
        }
    }

    private void LoadArrowProperties()
    {
        if (ProjectileStack is not { }) return;

        // the heck. what do you mean integer attributes get cast into longs. why do we even have a GetInt() method then?
        lightLevelBonus = (byte)ProjectileStack.Attributes.GetLong("lightLevelBonus");
        // var initialBurnTime = ProjectileStack.Attributes.GetFloat("initialBurnTime");
        // var burnTimeMultiplier = ProjectileStack.Attributes.GetFloat("burnTimeMultiplier");
    }

    private bool RenderParticles(Vec3d atPosition, IWorldAccessor world, float dt)
    {
        if (ParticleProperties != null && ParticleProperties.Length > 0)
        {
            if (dt > 0.025)
            {
                for (int i = 0; i < ParticleProperties.Length; i++)
                {
                    AdvancedParticleProperties bps = ParticleProperties[i];
                    bps.basePos.X = atPosition.X;
                    bps.basePos.Y = atPosition.Y + 0.12f;
                    bps.basePos.Z = atPosition.Z;

                    world.SpawnParticles(bps);
                }
                return true;
            }
        }
        return false;
    }
}