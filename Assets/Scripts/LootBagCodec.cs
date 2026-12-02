using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Convierte objetos (GearItem) a bytes y de vuelta, para mandarlos por la red dentro de una bolsa.
/// Se mandan los datos completos del objeto, así no depende de ningún catálogo.
/// No es un componente: no hay que agregarlo a ningún objeto.
/// </summary>
public static class LootBagCodec
{
    /// <summary>Tamaño máximo de una bolsa. Si los objetos no caben, se reparten en varias bolsas.</summary>
    public const int MaxPayloadBytes = 1024;

    /// <summary>Reparte los objetos en paquetes de bytes. Siempre devuelve al menos uno (puede ir vacío: bolsa solo de oro).</summary>
    public static List<byte[]> Pack(List<GearItem> items)
    {
        var result = new List<byte[]>();
        var current = new List<byte[]>();
        int size = 2; // el contador de objetos

        foreach (GearItem item in items)
        {
            if (item == null) continue;

            byte[] bytes = WriteItem(item);
            if (size + bytes.Length > MaxPayloadBytes && current.Count > 0)
            {
                result.Add(Join(current));
                current.Clear();
                size = 2;
            }
            current.Add(bytes);
            size += bytes.Length;
        }

        result.Add(Join(current));
        return result;
    }

    public static bool TryUnpack(byte[] data, List<GearItem> into)
    {
        try
        {
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms, Encoding.UTF8))
            {
                int count = r.ReadUInt16();
                for (int i = 0; i < count; i++) into.Add(ReadItem(r));
            }
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError("LootBagCodec: no se pudo leer la bolsa: " + ex.Message);
            return false;
        }
    }

    private static byte[] Join(List<byte[]> parts)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms, Encoding.UTF8))
        {
            w.Write((ushort)parts.Count);
            foreach (byte[] p in parts) w.Write(p);
            w.Flush();
            return ms.ToArray();
        }
    }

    private static byte[] WriteItem(GearItem item)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms, Encoding.UTF8))
        {
            w.Write(item.itemName ?? "");
            w.Write((byte)item.rarity);
            w.Write((byte)item.itemType);
            w.Write((ushort)Mathf.Clamp(item.quantity, 1, 65535));

            // Solo se escriben las estadísticas distintas de cero (marcadas en una máscara)
            int[] ints =
            {
                item.hp, item.mana, item.physicalAttack, item.demonAttack, item.hollyAttack,
                item.physicalDefense, item.demonDefense, item.hollyDefense, item.hpRegen, item.manaRegen
            };
            float[] floats =
            {
                item.movementSpeed, item.criticalChance, item.criticalBonus, item.weight, item.effectDuration
            };

            ushort mask = 0;
            for (int i = 0; i < ints.Length; i++) if (ints[i] != 0) mask |= (ushort)(1 << i);
            for (int i = 0; i < floats.Length; i++) if (floats[i] != 0f) mask |= (ushort)(1 << (ints.Length + i));

            w.Write(mask);
            for (int i = 0; i < ints.Length; i++) if (ints[i] != 0) w.Write(ints[i]);
            for (int i = 0; i < floats.Length; i++) if (floats[i] != 0f) w.Write(floats[i]);

            w.Flush();
            return ms.ToArray();
        }
    }

    private static GearItem ReadItem(BinaryReader r)
    {
        string name = r.ReadString();
        var rarity = (GearItem.Rarity)r.ReadByte();
        var type = (GearItem.ItemType)r.ReadByte();
        int quantity = r.ReadUInt16();

        ushort mask = r.ReadUInt16();
        int[] ints = new int[10];
        float[] floats = new float[5];
        for (int i = 0; i < ints.Length; i++) if ((mask & (1 << i)) != 0) ints[i] = r.ReadInt32();
        for (int i = 0; i < floats.Length; i++) if ((mask & (1 << (ints.Length + i))) != 0) floats[i] = r.ReadSingle();

        return new GearItem(
            name, rarity,
            ints[0], ints[1],                 // hp, mana
            floats[0], floats[1], floats[2],  // movementSpeed, criticalChance, criticalBonus
            ints[2], ints[3], ints[4],        // physicalAttack, demonAttack, hollyAttack
            ints[5], ints[6], ints[7],        // physicalDefense, demonDefense, hollyDefense
            floats[3],                        // weight
            ints[8], ints[9],                 // hpRegen, manaRegen
            floats[4],                        // effectDuration
            type
        ) { quantity = quantity };
    }
}
