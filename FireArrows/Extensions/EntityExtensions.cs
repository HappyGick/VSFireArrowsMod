using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace FireArrows.Extensions;

public static class EntityExtensions
{
    public static AssetLocation CodeWithVariantEntity(this Entity entity, string type, string value)
    {
        StringBuilder stringBuilder = new(entity.FirstCodePart());
        foreach (KeyValuePair<string, string> item in entity.Properties.Variant)
        {
            stringBuilder.Append('-');
            if (item.Key == type)
            {
                stringBuilder.Append(value);
            }
            else
            {
                stringBuilder.Append(item.Value);
            }
        }

        return new AssetLocation(entity.Code.Domain, stringBuilder.ToString());
    }
}