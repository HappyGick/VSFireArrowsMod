using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace FireArrows.Entities;

public class EntityBreakOnImpactWithBlocksArrow : EntityProjectile
{
    protected override bool TryAttackEntity(double impactSpeed)
    {
        bool res = base.TryAttackEntity(impactSpeed);
        // only execute if collided with blocks
        if (res || impactSpeed <= minAttackSpeed || World is IClientWorldAccessor || World.ElapsedMilliseconds <= msCollide + 250) return res;

        if (World.Rand.NextDouble() >= DropOnImpactChance)
        {
            Die();
        }

        return res;
    }
}