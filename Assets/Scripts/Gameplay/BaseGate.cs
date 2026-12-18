using UnityEngine;

namespace StopConvoy
{
    // The enemy base at the far end of a road: a hangar the convoy drives out of, set in a perimeter wall topped
    // with razor wire, with watchtowers and the rest of the enemy's vehicles parked behind it. Purely visual, built
    // from boxes (plating material), the vehicle models and a fence sprite; rebuilt with the level.
    // The game plane is XY and "up" is -Z, so a box of height h sits at z = -h / 2.
    public static class BaseGate
    {
        const float Width = 7.6f, Depth = 9f, Height = 3.4f, DoorWidth = 4f, DoorHeight = 2.5f, Wall = 0.7f;
        static readonly Color DoorGlow = new Color(3.2f, 1.5f, 0.35f);

        // `mouth` = where the road leaves the hangar, `outward` = the driving direction there.
        public static void Build(Transform parent, Vector2 mouth, Vector2 outward)
        {
            var mat = Resources.Load<Material>("Models/Materials/deck");
            if (mat == null) return;
            var root = new GameObject("BaseGate").transform;
            root.SetParent(parent, false);
            // local +Y = outward (towards the field), local +X = to the right when looking out of the door
            root.SetPositionAndRotation(mouth, Quaternion.LookRotation(Vector3.forward, outward));

            float side = (Width - DoorWidth) * 0.5f;
            // two door posts, the lintel over the door, the roof and the back of the hangar behind them
            Box(root, mat, new Vector3(-(DoorWidth + side) * 0.5f, -Wall * 0.5f, 0), new Vector3(side, Wall, Height));
            Box(root, mat, new Vector3((DoorWidth + side) * 0.5f, -Wall * 0.5f, 0), new Vector3(side, Wall, Height));
            Box(root, mat, new Vector3(0, -Wall * 0.5f, DoorHeight), new Vector3(DoorWidth, Wall, Height - DoorHeight));
            Box(root, mat, new Vector3(0, -Depth * 0.5f - Wall, Height - 0.3f), new Vector3(Width, Depth, 0.3f));
            Box(root, mat, new Vector3(-(Width - Wall) * 0.5f, -Depth * 0.5f - Wall, 0), new Vector3(Wall, Depth, Height));
            Box(root, mat, new Vector3((Width - Wall) * 0.5f, -Depth * 0.5f - Wall, 0), new Vector3(Wall, Depth, Height));

            // glowing frame around the doorway + hazard strips on the deck in front of it
            Glow(root, new Vector3(-DoorWidth * 0.5f, 0.02f, -DoorHeight * 0.5f), new Vector3(0.09f, DoorHeight, 1), true);
            Glow(root, new Vector3(DoorWidth * 0.5f, 0.02f, -DoorHeight * 0.5f), new Vector3(0.09f, DoorHeight, 1), true);
            Glow(root, new Vector3(0, 0.02f, -DoorHeight), new Vector3(DoorWidth, 0.09f, 1), true);
            Glow(root, new Vector3(-DoorWidth * 0.5f - 0.35f, 1.6f, 0), new Vector3(0.08f, 3.2f, 1), false);
            Glow(root, new Vector3(DoorWidth * 0.5f + 0.35f, 1.6f, 0), new Vector3(0.08f, 3.2f, 1), false);

            // light spilling out of the hangar and two warning lamps on the posts
            Lamp(root, new Vector3(0, -2.2f, -1.6f), new Color(1f, 0.6f, 0.25f), 9f, 7f);
            Lamp(root, new Vector3(-DoorWidth * 0.5f - 0.6f, 0.4f, -Height - 0.3f), new Color(1f, 0.3f, 0.15f), 5f, 5f);
            Lamp(root, new Vector3(DoorWidth * 0.5f + 0.6f, 0.4f, -Height - 0.3f), new Color(1f, 0.3f, 0.15f), 5f, 5f);

            // The perimeter: a wall either side of the hangar with razor wire on top and a watchtower at each end.
            var fence = Art.Load("fence_b", FenceTile);
            for (int flank = -1; flank <= 1; flank += 2)
            {
                float x0 = flank * Width * 0.5f, x1 = flank * WallReach, mid = (x0 + x1) * 0.5f, len = Mathf.Abs(x1 - x0);
                Box(root, mat, new Vector3(mid, -Wall * 0.5f, 0), new Vector3(len, Wall, WallHeight));
                Fence(root, fence, new Vector3(mid, -Wall * 0.5f, WallHeight), len, 0f);
                Box(root, mat, new Vector3(x1, -Wall * 0.5f, 0), new Vector3(1.6f, 1.6f, TowerHeight));
                Box(root, mat, new Vector3(x1, -Wall * 0.5f, TowerHeight), new Vector3(2.4f, 2.4f, 0.9f));
                Lamp(root, new Vector3(x1, 0.6f, -TowerHeight - 1.2f), new Color(1f, 0.25f, 0.12f), 7f, 8f);
                // razor-wire fences running from the base down both sides of the field
                Fence(root, fence, new Vector3(flank * FenceX, SideFence * 0.5f, 0), SideFence, 90f);
            }

            // The enemy's forces waiting their turn behind the wall: parked vehicles in two rows under floodlights.
            for (int i = 0; i < Parked.Length; i++)
            {
                int row = i / 5, col = i % 5;
                var slot = new GameObject("Parked").transform;
                slot.SetParent(root, false);
                slot.localPosition = new Vector3((col - 2) * 4.2f + (row == 1 ? 1.6f : 0f), -Depth - 4.5f - row * 4.4f, 0);
                slot.localRotation = Quaternion.Euler(0, 0, 90f + (i * 37 % 30) - 15f);   // nose towards the gate, a little untidy
                Models.Spawn(Parked[i], slot, 2.6f);
            }
            Lamp(root, new Vector3(-6f, -Depth - 6f, -5f), new Color(1f, 0.75f, 0.5f), 14f, 9f);
            Lamp(root, new Vector3(6f, -Depth - 9f, -5f), new Color(1f, 0.75f, 0.5f), 14f, 9f);
        }

        const float WallReach = 22f, WallHeight = 2.4f, TowerHeight = 5f, FenceTile = 3.2f, FenceX = 6.6f, SideFence = 44f;
        static readonly string[] Parked =
        {
            "tripo_apc", "tripo_heavy", "tripo_truck", "tripo_apc", "tripo_tanker",
            "tripo_heavy", "tripo_apc", "tripo_truck", "tripo_heavy", "tripo_apc",
        };

        // A standing strip of chain-link and razor wire: `at.z` = how high its bottom is, `turn` = 0 along the wall,
        // 90 running away from it down the field.
        static void Fence(Transform root, Sprite sprite, Vector3 at, float length, float turn)
        {
            if (sprite == null) return;
            var sr = new GameObject("Fence").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            float h = sprite.bounds.size.y;
            sr.transform.localPosition = new Vector3(at.x, at.y, -(at.z + h * 0.5f));
            sr.transform.localRotation = Quaternion.Euler(0, 0, turn) * Quaternion.Euler(-90f, 0, 0);
            sr.sprite = sprite;
            sr.sharedMaterial = Art.UnlitMat;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(length, h);
            sr.color = new Color(0.55f, 0.6f, 0.68f, 1f);
            sr.sortingLayerID = SortLayers.Units;
            sr.sortingOrder = 2;
        }

        // `at` = the centre of the box's footprint on the deck and how high its bottom is; `size` = (x, y, height).
        static void Box(Transform root, Material mat, Vector3 at, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Hull";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(at.x, at.y, -(at.z + size.z * 0.5f));
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // An unlit HDR bar: standing in the door's plane (facing the field) or lying on the deck.
        static void Glow(Transform root, Vector3 at, Vector3 size, bool standing)
        {
            var sr = new GameObject("Glow").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.transform.localPosition = at;
            if (standing)
            {
                // sprite X stays across the door, sprite Y goes up (-Z); the bar's long side is given in size.y for posts
                sr.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
                sr.transform.localScale = new Vector3(size.x, size.y, 1);
            }
            else sr.transform.localScale = size;
            sr.sprite = Art.Panel(1f, 1f, 0f, 0f, Color.white, Color.white);
            sr.sharedMaterial = Art.UnlitMat;
            sr.color = DoorGlow;
            sr.sortingLayerID = SortLayers.Fx;
            sr.sortingOrder = 5;
        }

        static void Lamp(Transform root, Vector3 at, Color color, float range, float intensity)
        {
            var l = new GameObject("GateLamp").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }
    }
}
