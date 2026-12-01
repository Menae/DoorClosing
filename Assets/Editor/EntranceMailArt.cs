// VIS-006 一度きりのシーン構築用。現行805のヒンジ・入力対象・文章を再利用する。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

public static class EntranceMailArt
{
    private const string OldName = "集合郵便受け_54戸_201-1006";
    private const string BankName = "集合郵便受け_45戸_201-1005";
    private const string MeshFile = "Assets/Models/VIS006MailMeshes.asset";
    private const string PaperFile = "Assets/Material/VIS006MailPrint.mat";
    private const string AtlasFile = "Assets/Texture/VIS006MailPrint.png";

    public static void Install(Transform hall, Transform entrance)
    {
        var bank = entrance.Find(BankName) ?? entrance.Find(OldName);
        if (!bank) throw new InvalidOperationException("Entrance mailbox bank is missing.");
        var roots = hall.gameObject.scene.GetRootGameObjects();
        var text = roots.SelectMany(r => r.GetComponentsInChildren<GameTextCollection>(true))
            .Single(c => c.name == "09_入口・ポスト・オートロック");
        var material = PrintMaterial();

        // All valid room entries (and their authored values) already point to this bank.
        const string prefix = "entrance.部屋番号_";
        text.entries.RemoveAll(e => e.key.StartsWith(prefix, StringComparison.Ordinal) &&
            int.TryParse(e.key.Substring(prefix.Length), out int room) && room % 100 > 5);
        EditorUtility.SetDirty(text);
        var retired = entrance.Find("旧ポスト_更新前_非表示");
        if (retired) Object.DestroyImmediate(retired.gameObject);
        for (int floor = 2; floor <= 10; floor++)
        {
            var sixth = bank.Find((floor * 100 + 6) + "_扉ヒンジ");
            if (sixth) Object.DestroyImmediate(sixth.gameObject);
        }
        bank.name = BankName;
        var body = bank.Find("箱体_幅2160高さ1080奥行274mm") ?? bank.Find("箱体_5列9段");
        body.name = "箱体_5列9段";
        CenterAndSize(body, -.18f, 1.82f);
        CenterAndSize(bank.Find("上端見切り"), -.18f, 1.84f);
        CenterAndSize(bank.Find("下端見切り"), -.18f, 1.84f);
        SetX(bank.Find("縦見切り1"), .739f);
        SetX(bank.Find("ポスト照明"), -.18f);
        foreach (int side in new[] { -1, 1 })
        {
            var rail = bank.Find("壁面固定レール" + side);
            if (rail) SetX(rail, -.18f + side * .67f);
        }

        var hardware = new Surface();
        var ownHardware = new Surface();
        var fixedFaces = new List<MeshRenderer>();
        Transform own = null;
        for (int floor = 2; floor <= 10; floor++)
            for (int unit = 1; unit <= 5; unit++)
            {
                int room = floor * 100 + unit;
                var hinge = bank.Find(room + "_扉ヒンジ");
                bool movable = room == 805;
                if (movable) own = hinge;
                MakeHardware(movable ? ownHardware : hardware, movable ? Vector3.zero : hinge.localPosition,
                    (floor - 2) * 5 + unit - 1);
                foreach (string name in new[] { "ダイヤル錠", "錠の指標" })
                    hinge.Find(name).GetComponent<MeshRenderer>().enabled = false;
                if (!movable)
                    foreach (string part in new[] { room + "_郵便受け", "番号プレート", "投函口", "投入口の返し" })
                        fixedFaces.Add(hinge.Find(part).GetComponent<MeshRenderer>());
            }

        Draw(bank, "名札とダイヤル_44戸", hardware.Mesh("VIS006MailMeshes"), material);
        Draw(own, "名札とダイヤル_805", ownHardware.Mesh("OwnHardware"), material);
        foreach (var group in fixedFaces.GroupBy(r => r.sharedMaterial))
        {
            var pieces = group.Select(r => new CombineInstance {
                mesh = r.GetComponent<MeshFilter>().sharedMesh,
                transform = bank.worldToLocalMatrix * r.localToWorldMatrix
            }).ToArray();
            var mesh = new Mesh { name = "FixedFaces_" + group.Key.name };
            mesh.CombineMeshes(pieces);
            var combined = Draw(bank, mesh.name, mesh, group.Key);
            combined.shadowCastingMode = group.First().shadowCastingMode;
            foreach (var source in group) source.enabled = false;
        }

        RefreshPapers(hall, entrance);
    }

    // Reapply paper art without rebuilding the bank, retargeting labels or touching the moving door.
    public static void RefreshPapers(Transform hall, Transform entrance)
    {
        var bank = entrance.Find(BankName);
        if (!bank) throw new InvalidOperationException("The fitted 45-unit mailbox bank is required.");
        var campaign = hall.gameObject.scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<HomecomingCampaign>(true)).Single();
        var residents = new List<Transform>();
        for (int floor = 2; floor <= 10; floor++)
            for (int unit = 1; unit <= 5; unit++)
            {
                int room = floor * 100 + unit;
                if (room != 805) residents.Add(bank.Find(room + "_扉ヒンジ").Find("投函口"));
            }

        var material = PrintMaterial();
        var own = bank.Find("805_扉ヒンジ");
        var personal = new Surface();
        var mid = own.localPosition + new Vector3(.276f, -.008f, -.0041f);
        var page = Stock(Paper.Pizza);
        var left = mid + new Vector3(-.048f,.026f,0);
        var right = mid + new Vector3(.046f,.032f,0);
        var fold = Vector3.Lerp(left,right,.65f) - Vector3.forward*.0011f;
        var bottom = new Vector3(.004f,-.058f,0);
        personal.Quad(left,fold,fold+bottom,left+bottom,Slice(page,0,0,.65f,1));
        personal.Quad(fold,right,right+bottom,fold+bottom,Slice(page,.65f,0,.35f,1));
        Draw(bank, "805内部の折込チラシ", personal.Mesh("OwnLeaflet"), material);
        AddNights(bank, residents, campaign, material);
        AssetDatabase.SaveAssets();
    }

    private static void SetX(Transform transform, float x)
    {
        var position = transform.localPosition;
        position.x = x;
        transform.localPosition = position;
    }

    private static void CenterAndSize(Transform transform, float center, float width)
    {
        SetX(transform, center);
        var size = transform.localScale;
        size.x = width;
        transform.localScale = size;
    }

    private static Material PrintMaterial()
    {
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasFile);
        if (!atlas) throw new InvalidOperationException("Generate and import " + AtlasFile);
        var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasFile);
        if (importer.maxTextureSize != 1024 || importer.wrapMode != TextureWrapMode.Clamp || importer.anisoLevel != 4)
        {
            importer.maxTextureSize = 1024;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasFile);
        }
        var material = AssetDatabase.LoadAssetAtPath<Material>(PaperFile);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "VIS006MailPrint" };
            AssetDatabase.CreateAsset(material, PaperFile);
        }
        material.SetTexture("_BaseMap", atlas);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", .24f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.doubleSidedGI = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    // Atlas regions in pixels; inset UVs keep printed stock separate at the mip edges.
    private static Rect Region(float x, float top, float width, float height) =>
        new Rect((x + 1) / 1024, 1 - (top + height - 1) / 1024, (width - 2) / 1024, (height - 2) / 1024);
    private enum Paper { Pizza, Property, Utility, Newspaper, LongEnvelope, KraftEnvelope, Postcard, NewsColumns, Reverse }
    private static Rect Stock(Paper type) => Region((int)type % 3 * 256, (int)type / 3 * 256, 256, 256);
    private static Rect Slice(Rect r, float x, float y, float w, float h) =>
        new Rect(r.x + x*r.width, r.y + y*r.height, w*r.width, h*r.height);
    private static Vector2 UV(Rect r, float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);

    private static void MakeHardware(Surface surface, Vector3 origin, int index)
    {
        var dial = origin + new Vector3(.321f, -.018f, -.0062f);
        const int segments = 24;
        var steel = Region(791, 270, 66, 36);
        var rubber = Region(890, 270, 66, 36);
        var dialFace = Region(778, 10, 236, 236);
        Vector3 Rim(float radius, float depth, float angle) =>
            dial + new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), -depth);
        Vector2 DialUV(float angle)
        {
            float offset = index * .63f;
            return UV(dialFace, .5f + .5f * Mathf.Cos(angle + offset), .5f + .5f * Mathf.Sin(angle + offset));
        }
        for (int j = 0; j < segments; j++)
        {
            float a = j * 2 * Mathf.PI / segments, b = (j + 1) * 2 * Mathf.PI / segments;
            float ra = j % 2 == 0 ? .0144f : .0134f, rb = j % 2 == 0 ? .0134f : .0144f;
            surface.Quad(Rim(.0174f, 0, b), Rim(.0174f, 0, a), Rim(.0162f, .0025f, a), Rim(.0162f, .0025f, b), steel);
            surface.Quad(Rim(.0162f, .0025f, b), Rim(.0162f, .0025f, a), Rim(ra, .0025f, a), Rim(rb, .0025f, b), steel);
            surface.Quad(Rim(rb, .0025f, b), Rim(ra, .0025f, a), Rim(ra, .0105f, a), Rim(rb, .0105f, b), rubber);
            surface.Quad(Rim(rb, .0105f, b), Rim(ra, .0105f, a), Rim(.0126f, .0115f, a), Rim(.0126f, .0115f, b), rubber);
            surface.Triangle(Rim(0, .0115f, 0), Rim(.0126f, .0115f, b), Rim(.0126f, .0115f, a),
                UV(dialFace, .5f, .5f), DialUV(b), DialUV(a));
        }
        // A small fixed arrow sits above the rotating scale.
        var tick = dial + new Vector3(0, .021f, -.0011f);
        surface.Triangle(tick+new Vector3(-.002f,.002f,0),tick+new Vector3(.002f,.002f,0),tick+Vector3.down*.002f,
            UV(rubber,0,1),UV(rubber,1,1),UV(rubber,.5f,0));
        var label = Region(4 + index % 6 * 170, 772 + index / 6 * 31, 160, 28);
        var center = origin + new Vector3(.19f + Mathf.Sin(index)*.006f, -.021f, -.0069f);
        var rotation = Quaternion.Euler(0, 0, Mathf.Sin(index*2.2f)*2.8f);
        Vector3 Corner(float x, float y, float z) => center + rotation * new Vector3(x,y,z);
        surface.Quad(Corner(-.054f,.011f,0),Corner(.043f,.011f,0),Corner(.043f,-.011f,0),Corner(-.054f,-.011f,0),
            new Rect(label.x,label.y,label.width*.90f,label.height));
        surface.Quad(Corner(.043f,.011f,0),Corner(.054f,.010f,-.0025f),Corner(.054f,-.012f,-.001f),Corner(.043f,-.011f,0),
            new Rect(label.x + label.width*.90f,label.y,label.width*.10f,label.height));
    }

    private static float Between(Random rng, float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

    private static void AddNights(Transform bank, List<Transform> boxes, HomecomingCampaign campaign, Material material)
    {
        var random = new Random(198506);
        var order = boxes.OrderBy(_ => random.Next()).ToArray();
        var stacks = new Dictionary<Transform, int>();
        var layers = new GameObject[5];
        int occupied = 0;
        int[] newSlots = { 4, 8, 12, 11, 9 };
        int[] extra = { 0, 0, 2, 9, 17 };
        for (int night = 0; night < layers.Length; night++)
        {
            var surface = new Surface();
            for (int i = 0; i < newSlots[night]; i++) Insert(order[occupied++]);
            // Some occupants collect nothing for several days. Their slots build up, especially below.
            var crowded = order.Take(occupied).OrderBy(slot =>
                bank.InverseTransformPoint(slot.position).y + Between(random,-.47f,.47f)).Take(extra[night]).ToArray();
            foreach (var slot in crowded) Insert(slot);
            if (night == 4)
                for (int i = 0; i < 18; i++) FallenSheet(surface, random, i);
            var layer = Draw(bank, "他戸の郵便物_追加" + night, surface.Mesh("Night" + night), material);
            layers[night] = layer.gameObject;
            layers[night].SetActive(night == 0);

            void Insert(Transform slot)
            {
                stacks.TryGetValue(slot, out int stack);
                stacks[slot] = stack + 1;
                InsertedSheet(surface, bank, slot, random, night, stack);
            }
        }
        var display = bank.GetComponent<MailOverflowPresentation>() ?? bank.gameObject.AddComponent<MailOverflowPresentation>();
        var so = new SerializedObject(display);
        so.FindProperty("campaign").objectReferenceValue = campaign;
        var array = so.FindProperty("additions");
        array.arraySize = layers.Length;
        for (int i = 0; i < layers.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = layers[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool News(Paper paper) => paper == Paper.Newspaper || paper == Paper.NewsColumns;
    private static bool Envelope(Paper paper) => paper == Paper.LongEnvelope || paper == Paper.KraftEnvelope;

    private static void InsertedSheet(Surface surface, Transform bank, Transform slot, Random rng, int night, int stack)
    {
        var mouth = bank.InverseTransformPoint(slot.position);
        bool lower = mouth.y < 1.20f;
        bool spill = lower && night >= 2 && (stack > 0 || rng.Next(3) == 0);
        var stock = spill && rng.Next(2) == 0 ? Paper.Newspaper : (Paper)rng.Next(9);
        bool stiff = Envelope(stock) || stock == Paper.Postcard;
        float width = stock switch
        {
            Paper.Newspaper or Paper.NewsColumns => Between(rng,.185f,.252f),
            Paper.Postcard => rng.Next(2) == 0 ? .100f : .148f,
            Paper.LongEnvelope => rng.Next(3) == 0 ? .205f : .115f,
            Paper.KraftEnvelope => Between(rng,.155f,.221f),
            _ => Between(rng,.100f,.202f)
        };
        // Start inside the dark slit. Both corners stay between its ends even for broad newspapers.
        float clearance = (slot.localScale.x - width)*.5f - .002f;
        float offset = stack == 0 ? Between(rng,-clearance,clearance) :
            (stack % 2 == 1 ? -1 : 1)*Between(rng,.35f,1f)*clearance;
        mouth += new Vector3(offset, -.0014f + .00125f*stack, -slot.localScale.z*.5f + .004f);
        float exposed = Between(rng,.040f,.114f + night*.010f);
        if (rng.Next(4) == 0 && !spill) exposed = Between(rng,.012f,.038f);
        if (spill) exposed = Between(rng,.145f,.251f);
        if (stock == Paper.Postcard) exposed = Mathf.Min(exposed, width > .12f ? .090f : .134f);
        // Paper one storey above the player's own slot leaves its number and opening clear.
        if (slot.parent.name == "905_扉ヒンジ") exposed = Mathf.Min(exposed,.071f);
        float hang = stiff ? Between(rng,-.06f, spill ? .39f : .26f) :
            spill ? Between(rng,.83f,1f) : Between(rng,.18f,.94f);
        float reach = Mathf.Sqrt(1f - hang*hang);
        float lean = Between(rng,-.41f,.41f) * exposed * (stiff ? .58f : 1);
        float turn = Between(rng,-.27f,.27f) * Mathf.Min(width,exposed) * (stiff ? .40f : 1);
        float twist = Between(rng,-.28f,.28f) * Mathf.Min(width,exposed) * (stiff ? .20f : 1);
        float ridge = stiff ? Between(rng,.0006f,.003f) : Between(rng,.004f,.019f);
        float fold = Between(rng,.24f,.70f);
        float curl = stiff ? Between(rng,-.002f,.002f) : Between(rng,-.012f,.016f);
        float corner = rng.Next(2) == 0 ? 0 : 1;
        float lengthInPrint = Mathf.Clamp(exposed/(News(stock) ? .34f : .23f),.085f,.96f);
        bool reversed = rng.Next(2) == 0;
        var page = Stock(stock);

        Vector3 Point(float u, float t)
        {
            float side = u-.5f;
            float spine = stiff ? 4*u*(1-u) : Mathf.Max(0,Mathf.Min(u/fold,(1-u)/(1-fold)));
            float end = Mathf.Clamp01((t-.73f)/.27f) * (corner == 0 ? 1-u : u);
            float sag = hang*exposed*t*(stiff ? .65f+.35f*t : t);
            // The first few millimetres bridge the lower lip. Then paper rolls down and fans sideways.
            float outward = .016f*Mathf.Min(1,t/.26f) + reach*exposed*t + ridge*spine*t;
            return mouth + new Vector3(side*width + lean*t*t,
                -sag + twist*side*t*t + curl*end*end + ridge*spine*t*(1-hang),
                -outward - turn*side*t*t);
        }

        // Map only the part that remains out of the slot. The free edge can be either end of the print.
        Rect Ink(float u, float t, float w, float length)
        {
            if (reversed) return Slice(page,1-u,1-(1-t-length)*lengthInPrint,-w,-length*lengthInPrint);
            return Slice(page,u,(1-t-length)*lengthInPrint,w,length*lengthInPrint);
        }
        float[] across = { 0, fold, 1 };
        float[] along = { 0, .26f, .57f, .78f, 1 };
        for (int i = 1; i < across.Length; i++)
        {
            float u = across[i-1], v = across[i];
            // Envelopes curve continuously across their width. On a folded leaflet the two
            // panels meet at a crease, so sample each panel's own side of that boundary.
            float minU = stiff ? 0 : u, maxU = stiff ? 1 : v;
            (Vector3, Vector3) Corner(float at, int row)
            {
                float t = along[row];
                var acrossTangent = Point(Mathf.Min(maxU,at+.035f),t) - Point(Mathf.Max(minU,at-.035f),t);
                var alongTangent = Point(at,along[Mathf.Min(row+1,along.Length-1)]) - Point(at,along[Mathf.Max(0,row-1)]);
                return (Point(at,t), Vector3.Cross(acrossTangent.normalized,alongTangent.normalized).normalized);
            }
            for (int j = 1; j < along.Length; j++)
                surface.SmoothQuad(Corner(u,j-1),Corner(v,j-1),Corner(v,j),Corner(u,j),
                    Ink(u,along[j-1],v-u,along[j]-along[j-1]));
        }

        if (stiff) return;
        // The folded section shows two leaves separated at one corner. Its free edge casts a thin line.
        float overhang = News(stock) ? .007f : .003f;
        var edge = Stock(News(stock) ? Paper.NewsColumns : Paper.Reverse);
        for (int i = 1; i < across.Length; i++)
        {
            float a = across[i-1], b = across[i];
            Vector3 Under(float u) => Point(u,1) + new Vector3(.0015f,
                -overhang*(.26f + Mathf.Abs(u-corner)), -.002f-overhang*u);
            var left = Point(a,1);
            var right = Point(b,1);
            var leftLip = Under(a);
            var rightLip = Under(b);
            var leftNormal = Vector3.Cross((right-left).normalized,(leftLip-left).normalized).normalized;
            var rightNormal = Vector3.Cross((right-left).normalized,(rightLip-right).normalized).normalized;
            surface.SmoothQuad((left,leftNormal),(right,rightNormal),(rightLip,rightNormal),(leftLip,leftNormal),
                Slice(edge,a,.12f,b-a,.04f));
        }
    }

    private static void FallenSheet(Surface surface, Random rng, int i)
    {
        // Loose fans below the box with a few individual sheets sliding out towards the vestibule.
        // Centres are authored in the bank's local frame. The left wall is at z = +.03 m.
        Vector2[] centres = {
            new(-.79f,-.29f), new(-.65f,-.36f), new(-.92f,-.41f), new(-.69f,-.52f),
            new(.13f,-.22f), new(.20f,-.31f), new(.33f,-.29f), new(.29f,-.42f),
            new(-.68f,-.40f), new(-.75f,-.43f), new(.64f,-.56f), new(-.12f,-.72f),
            new(-1.18f,-.62f), new(.83f,-.33f), new(-.38f,-.19f), new(-.96f,-.89f),
            new(.20f,-.34f), new(.96f,-.74f)
        };
        var stock = i % 5 == 0 ? Paper.Newspaper : (Paper)rng.Next(9);
        float width = stock == Paper.Postcard ? .105f : News(stock) ? .255f : Between(rng,.112f,.213f);
        float length = stock == Paper.Postcard ? .149f : News(stock) ? .325f : Between(rng,.177f,.291f);
        float yaw = Between(rng,-85,85) + (i%3==0 ? 180 : 0);
        var rotation = Quaternion.Euler(0,yaw,0);
        var pos = centres[i];
        // Raise only successive sheets in the two actual piles.
        float height = .0012f + (i < 4 ? i : i < 8 ? i-4 : i is 8 or 9 ? i-4 : i==16 ? 6 : 0)*.0016f;
        var center = new Vector3(pos.x, height, pos.y);
        float crease = stock == Paper.Postcard || Envelope(stock) ? .0013f : Between(rng,.002f,.012f);
        float dogEar = i%4 == 0 ? Between(rng,.016f,.033f) : .0017f;
        var page = Stock(stock);
        Vector3 P(float x, float z, float y) => center + rotation*new Vector3((x-.5f)*width,y,(z-.5f)*length);
        // Split the tip along its own diagonal so the turned corner lifts off the floor.
        surface.Quad(P(0,1,0),P(1,1,.0005f),P(1,.37f,crease),P(0,.37f,crease),Slice(page,0,.37f,1,.63f));
        surface.Quad(P(0,.37f,crease),P(1,.37f,crease),P(1,.21f,0),P(0,.21f,0),Slice(page,0,.21f,1,.16f));
        surface.Quad(P(0,.21f,0),P(.78f,.21f,0),P(.78f,0,0),P(0,0,.001f),Slice(page,0,0,.78f,.21f));
        var a = P(.78f,.21f,0);
        var b = P(1,.21f,0);
        var c = P(.78f,0,0);
        surface.Triangle(a,b,c,UV(page,.78f,.21f),UV(page,1,.21f),UV(page,.78f,0));
        surface.Triangle(c,b,P(.98f,.018f,dogEar),UV(page,.78f,0),UV(page,1,.21f),UV(page,1,0));
    }

    private static MeshRenderer Draw(Transform parent, string name, Mesh mesh, Material material)
    {
        var stored = AssetDatabase.LoadAllAssetsAtPath(MeshFile).OfType<Mesh>().FirstOrDefault(m => m.name == mesh.name);
        if (stored)
        {
            ReplaceGeometry(mesh, stored);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(stored);
        }
        else
        {
            stored = mesh;
            if (AssetDatabase.LoadMainAssetAtPath(MeshFile)) AssetDatabase.AddObjectToAsset(stored, MeshFile);
            else AssetDatabase.CreateAsset(stored, MeshFile);
        }
        var child = parent.Find(name);
        if (!child)
        {
            child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            child.SetParent(parent, false);
        }
        child.GetComponent<MeshFilter>().sharedMesh = stored;
        var renderer = child.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    // Update the persistent Mesh through the native mesh API. CopySerialized can leave the
    // existing render buffers alive after the CPU-side serialized geometry changes.
    private static void ReplaceGeometry(Mesh source, Mesh target)
    {
        using var snapshot = Mesh.AcquireReadOnlyMeshData(source);
        var input = snapshot[0];
        var replacement = Mesh.AllocateWritableMeshData(1);
        try
        {
            var output = replacement[0];
            output.SetVertexBufferParams(input.vertexCount, source.GetVertexAttributes());
            for (int stream = 0; stream < input.vertexBufferCount; stream++)
                input.GetVertexData<byte>(stream).CopyTo(output.GetVertexData<byte>(stream));

            var indexBytes = input.GetIndexData<byte>();
            int indexSize = input.indexFormat == IndexFormat.UInt16 ? sizeof(ushort) : sizeof(uint);
            output.SetIndexBufferParams(indexBytes.Length / indexSize, input.indexFormat);
            indexBytes.CopyTo(output.GetIndexData<byte>());
            output.subMeshCount = input.subMeshCount;
            for (int i = 0; i < input.subMeshCount; i++)
                output.SetSubMesh(i, input.GetSubMesh(i), MeshUpdateFlags.DontRecalculateBounds);
        }
        catch
        {
            replacement.Dispose();
            throw;
        }
        Mesh.ApplyAndDisposeWritableMeshData(replacement, target, MeshUpdateFlags.DontRecalculateBounds);
        target.bounds = source.bounds;
        target.UploadMeshData(false);
    }

    private sealed class Surface
    {
        private readonly List<Vector3> points = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Vector2> uv = new();
        private readonly List<int> indices = new();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect rect)
        {
            Triangle(a,b,c,UV(rect,0,1),UV(rect,1,1),UV(rect,1,0));
            Triangle(a,c,d,UV(rect,0,1),UV(rect,1,0),UV(rect,0,0));
        }

        public void SmoothQuad((Vector3 point, Vector3 normal) a, (Vector3 point, Vector3 normal) b,
            (Vector3 point, Vector3 normal) c, (Vector3 point, Vector3 normal) d, Rect rect)
        {
            int start = points.Count;
            void Corner((Vector3 point, Vector3 normal) corner, float u, float v)
            {
                points.Add(corner.point);
                normals.Add(corner.normal);
                uv.Add(UV(rect,u,v));
            }
            Corner(a,0,1); Corner(b,1,1); Corner(c,1,0); Corner(d,0,0);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            indices.Add(start); indices.Add(start+2); indices.Add(start+3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            var normal = Vector3.Cross(b-a,c-a);
            // Dial facets are smaller than Unity's normalization threshold.
            normal /= normal.magnitude;
            int start = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            uv.Add(uvA); uv.Add(uvB); uv.Add(uvC);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
        }

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
