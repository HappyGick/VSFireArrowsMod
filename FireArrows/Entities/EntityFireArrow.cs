using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using FireArrows.Extensions;
using Vintagestory.API.Server;
using Vintagestory.API.Client;
using System.Linq;
using Vintagestory.API.Datastructures;
using System;

namespace FireArrows.Entities;

public class EntityFireArrow : EntityBreakOnImpactWithBlocksArrow
{
    private float accDt = 0;

    private byte lightLevelBonus = 0;
    private float additionalGravity = 1;

    AdvancedParticleProperties[] ParticleProperties = [];

    float IgniteChanceOnImpact = 0f;

    public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
    {
        base.Initialize(properties, api, InChunkIndex3d);

        if (api.Side == EnumAppSide.Server)
        {
            var behaviorDespawn = GetBehavior<EntityBehaviorDespawn>();
            if (behaviorDespawn != null)
            {
                RemoveBehavior(behaviorDespawn);
            }
            behaviorDespawn = new EntityBehaviorDespawn(this);
            AddBehavior(behaviorDespawn);
            float duration = 10;
            if (Properties.Variant["state"] == "lit")
            {
                var projStackAttrs = ProjectileStack.Attributes;
                duration = projStackAttrs.GetInt("durationSeconds", -1) * projStackAttrs.GetFloat("durationMultiplier", 1);
                if (duration < 0)
                {
                    if (ProjectileStack.Collectible?.Attributes != null)
                    {
                        var firearrowattrs = ProjectileStack.ItemAttributes["firearrows"];
                        duration = firearrowattrs["durationSeconds"].AsInt(10) * firearrowattrs["durationMultiplier"].AsFloat(1);
                    }
                    else
                    {
                        duration = 10;
                    }
                }
            }
            behaviorDespawn.Initialize(properties, JsonObject.FromJson($"{{\"minSeconds\": {duration} }}"));
            var bonusIgniteChance = ProjectileStack.Attributes.GetFloat("bonusIgniteChance", 0);
            if (ProjectileStack.Collectible?.Attributes != null)
                IgniteChanceOnImpact = ProjectileStack.ItemAttributes["igniteChanceOnImpact"].AsFloat(0);
            IgniteChanceOnImpact += bonusIgniteChance;
        }

        LoadArrowProperties();

        byte[] hsv = properties.Attributes["lightHsv"].AsArray<byte>([0, 0, 0]);
        if (hsv[2] > 0) hsv[2] += lightLevelBonus;
        LightHsv = hsv;
        ParticleProperties = [.. (from e in properties.Attributes["particleProperties"].AsArray<AdvancedParticleProperties>([]) where e != null select e)];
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
            if (Properties.Variant["material"] != "crude")
            {
                this.SpawnUnlitVariant();
            }
            Api.World.PlaySoundAt(new AssetLocation("sounds/effect/extinguish"), Pos.X + 0.5, Pos.InternalY + 0.75, Pos.Z + 0.5, null, false, 16);
            Die(EnumDespawnReason.Removed);
        }
    }

    public override void Die(EnumDespawnReason reason = EnumDespawnReason.Death, DamageSource damageSourceForDeath = null)
    {
        LightHsv = [];
        ParticleProperties = [];
        EnumDespawnReason newReason = reason;
        
        if (reason == EnumDespawnReason.Expire)
        {
            newReason = EnumDespawnReason.Combusted;
        }

        if (newReason == EnumDespawnReason.Combusted)
        {
            this.SpawnEmptyVariant();
        }
        
        base.Die(newReason, damageSourceForDeath);
    }

    protected override void ImpactOnEntity(Entity target)
    {
        if (!Alive) return;

        bool canDealDamage = CanDealDamage(target);

        if (canDealDamage && World.Side == EnumAppSide.Server)
        {
            World.PlaySoundAt(impactSound, this, null, false, 24);

            bool dealtDamage = DealDamage(target);

            if (dealtDamage && World.Rand.NextDouble() < IgniteChanceOnImpact)
            {
                target.Ignite();
            }

            DamageProjectile(target);

            if (FiredBy is EntityPlayer player && dealtDamage)
            {
                World.PlaySoundFor(hitNotifySound, player.Player, false, 24);
            }
        }

        EntityHit = true;
        msCollide = World.ElapsedMilliseconds;
        Pos.Motion.Set(0, 0, 0);
    }

    private void SpawnEmptyVariant()
    {
        AssetLocation newCode = this.CodeWithVariantEntity("state", "empty");
        var type = World.GetEntityType(newCode);
        if (type == null)
        {
            return;
        }
        
        Entity newEntity = World.Api.ClassRegistry.CreateEntity(type);
        var entityarrow = newEntity as IProjectile;

        var projstack = ProjectileStack;
        if (projstack == null)
        {
            World.Logger.Warning("[FireArrows] entity {0} does not have a ProjectileStack! Unfortunately, it will be lost forever.", EntityId);
            return;
        }

        var coll = projstack.Collectible;
        if (coll == null)
        {
            World.Logger.Warning("[FireArrows] Could not find collectible object corresponding to entity {0}.", EntityId);
            return;
        }
        var assetLoc = coll.CodeWithVariant("state", "empty");

        var item = World.GetItem(assetLoc);
        if (item == null)
        {
            return;
        }
        var stack = new ItemStack(item, projstack.StackSize);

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

    private void SpawnUnlitVariant()
    {
        AssetLocation newCode = this.CodeWithVariantEntity("state", "empty");
        var type = World.GetEntityType(newCode);
        if (type == null)
        {
            newCode = this.CodeWithVariantEntity("state", "extinct");
            type = World.GetEntityType(newCode);
        }
        
        Entity newEntity = World.Api.ClassRegistry.CreateEntity(type);
        var entityarrow = newEntity as IProjectile;

        var projstack = ProjectileStack;
        if (projstack == null)
        {
            World.Logger.Warning("[FireArrows] entity {0} does not have a ProjectileStack! Unfortunately, it will be lost forever.", EntityId);
            return;
        }

        var coll = projstack.Collectible;
        if (coll == null)
        {
            World.Logger.Warning("[FireArrows] Could not find collectible object corresponding to entity {0}.", EntityId);
            return;
        }

        var assetLoc = coll.CodeWithVariant("state", "empty");
        var item = World.GetItem(assetLoc);
        if (item == null)
        {
            assetLoc = coll.CodeWithVariant("state", "extinct");
            item = World.GetItem(assetLoc);
        }
        var stack = new ItemStack(item, projstack.StackSize);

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

    private void LoadArrowProperties()
    {
        if (ProjectileStack is not { }) return;

        lightLevelBonus = (byte)ProjectileStack.Attributes.GetInt("lightLevelBonus");
        additionalGravity = ProjectileStack.Attributes.GetFloat("gravityMultiplier", 1f);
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