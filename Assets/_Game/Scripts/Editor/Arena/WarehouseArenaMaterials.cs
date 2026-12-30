using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>창고 경기장의 텍스처와 재질을 만들거나, 이미 있으면 같은 에셋을 갱신한다.</summary>
public sealed class WarehouseArenaMaterials
{
    public const string Folder = "Assets/_Game/Environment/WarehouseArena/Generated/";

    public readonly Material Court, Line, Apron, Wall, Dado, Roof, MuralWest, MuralEast, Steel, Window, Skylight;
    public readonly Material LightStrip, LedSide, LedWest, LedEast, BoardShell, Glass, GlassFrame, Shaft;
    public readonly Material Shutter, SeatBlue, SeatRed, SeatIvory, StandConcrete;

    public WarehouseArenaMaterials()
    {
        Directory.CreateDirectory(Folder);
        Texture2D court = ArenaTexturePainter.Court(Folder + "Court.png");
        ArenaSurface courtDetail = ArenaTexturePainter.CourtDetail(Folder + "CourtDetail");
        ArenaSurface panel = ArenaTexturePainter.Panel(Folder + "Panel");
        ArenaSurface concrete = ArenaTexturePainter.Concrete(Folder + "Concrete");
        ArenaSurface metal = ArenaTexturePainter.PaintedMetal(Folder + "PaintedMetal");
        ArenaSurface block = ArenaTexturePainter.PaintedBlock(Folder + "PaintedBlock");
        Texture2D sky = ArenaTexturePainter.Sky(Folder + "Sky.png");
        Texture2D led = ArenaTexturePainter.LedMask(Folder + "LedMask.png");

        const float concreteTile = 1f / ArenaTexturePainter.ConcreteMeters, metalTile = 1f / ArenaTexturePainter.MetalMeters;
        const float panelTile = 1f / ArenaTexturePainter.PanelMeters;
        Court = Lit("Court", Color.white, 1f);
        SmoothnessFromAlbedo(Court, court, Vector2.one);
        Detail(Court, courtDetail, new Vector2(72f, 36f) / ArenaTexturePainter.CourtDetailMeters, 1f, 0.5f);

        Line = Lit("Line", new Color(0.93f, 0.94f, 0.92f), 0.45f);
        Detail(Line, courtDetail, Vector2.one / ArenaTexturePainter.CourtDetailMeters, 1f, 0.5f);
        Apron = Textured("Apron", new Color(0.33f, 0.36f, 0.45f), concrete, concreteTile, 0.95f);
        StandConcrete = Textured("StandConcrete", new Color(0.50f, 0.53f, 0.60f), concrete, concreteTile, 0.6f);
        Wall = Textured("Wall", new Color(0.82f, 0.88f, 0.97f), panel, panelTile, 0.8f);
        Dado = Textured("Dado", new Color(0.12f, 0.16f, 0.30f), concrete, concreteTile, 0.9f);
        Roof = Textured("Roof", new Color(0.82f, 0.86f, 0.90f), panel, panelTile, 0.7f);
        MuralWest = Mural("MuralWest", true, block);
        MuralEast = Mural("MuralEast", false, block);
        Shutter = Textured("Shutter", new Color(0.56f, 0.62f, 0.72f), metal, metalTile, 0.75f);
        Steel = Textured("Steel", new Color(0.11f, 0.16f, 0.29f), metal, metalTile, 0.85f);

        Window = Emissive("Window", Color.white, 1.05f, sky, new Vector2(1f / 29f, 1f / 14f));
        Skylight = Emissive("Skylight", Color.white, 1.35f, sky, new Vector2(1f / 24f, 1f / 14f));
        LightStrip = Emissive("LightStrip", new Color(1f, 0.96f, 0.88f), 1.9f);

        LedSide = Led("LedSide", led, new Color(1.5f, 1.55f, 1.6f), new Color(0.1f, 1.2f, 1.1f), 26f);
        LedWest = Led("LedWest", led, new Color(1.5f, 1.55f, 1.6f), new Color(0.15f, 0.55f, 2.2f), 26f);
        LedEast = Led("LedEast", led, new Color(1.5f, 1.55f, 1.6f), new Color(2.2f, 0.35f, 0.25f), 26f);
        BoardShell = Lit("BoardShell", new Color(0.05f, 0.06f, 0.10f), 0.6f);
        GlassFrame = Lit("GlassFrame", new Color(0.85f, 0.88f, 0.92f), 0.65f);
        Glass = Transparent("Glass", new Color(0.75f, 0.92f, 1f, 0.05f), 0.92f);

        SeatBlue = Lit("SeatBlue", new Color(0.10f, 0.30f, 0.86f), 0.55f);
        SeatRed = Lit("SeatRed", new Color(0.90f, 0.20f, 0.17f), 0.55f);
        SeatIvory = Lit("SeatIvory", new Color(0.90f, 0.90f, 0.87f), 0.55f);

        Shaft = Get("Shaft", "Futsal/Light Shaft");
        Shaft.SetColor("_Color", new Color(0.055f, 0.068f, 0.08f));
        Shaft.SetFloat("_Length", 1f);
    }

    private static Material Mural(string name, bool blue, ArenaSurface block)
    {
        Texture2D art = ArenaTexturePainter.Mural(Folder + name + ".png", blue);
        Material material = Lit(name, Color.white, 0.38f);
        material.SetTexture("_BaseMap", art);
        Detail(material, block, new Vector2(32f, 7f), 1f, 1f);
        return material;
    }

    private static Material Lit(string name, Color color, float smoothness)
    {
        Material material = Get(name, "Universal Render Pipeline/Lit");
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        return material;
    }

    private static Material Textured(string name, Color color, ArenaSurface surface, float tilesPerMeter, float smoothness)
    {
        Material material = Lit(name, color, smoothness);
        SmoothnessFromAlbedo(material, surface.Color, Vector2.one * tilesPerMeter);
        material.SetTexture("_BumpMap", surface.Normal);
        material.EnableKeyword("_NORMALMAP");
        return material;
    }

    private static void SmoothnessFromAlbedo(Material material, Texture2D texture, Vector2 tiling)
    {
        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", tiling);
        material.SetFloat("_SmoothnessTextureChannel", 1f);
        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
    }

    /// <summary>큰 그림 위에 가까이에서 보이는 고운 질감을 겹친다.</summary>
    private static void Detail(Material material, ArenaSurface surface, Vector2 tiling, float colorStrength, float bumpStrength)
    {
        material.SetTexture("_DetailAlbedoMap", surface.Color);
        material.SetTexture("_DetailNormalMap", surface.Normal);
        material.SetTextureScale("_DetailAlbedoMap", tiling);
        material.SetFloat("_DetailAlbedoMapScale", colorStrength);
        material.SetFloat("_DetailNormalMapScale", bumpStrength);
        material.EnableKeyword("_DETAIL_MULX2");
    }

    private static Material Emissive(string name, Color color, float intensity, Texture2D picture = null, Vector2 tilesPerMeter = default)
    {
        Material material = Lit(name, color * 0.5f, 0.6f);
        material.SetColor("_EmissionColor", (color * intensity).linear);
        material.EnableKeyword("_EMISSION");
        if (picture != null)
        {
            material.SetColor("_BaseColor", Color.black);
            material.SetTexture("_BaseMap", picture);
            material.SetTexture("_EmissionMap", picture);
            material.SetTextureScale("_BaseMap", tilesPerMeter);
        }
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        return material;
    }

    private static Material Led(string name, Texture2D mask, Color text, Color pattern, float speed)
    {
        Material material = Get(name, "Futsal/LED Board");
        material.SetTexture("_Mask", mask);
        material.SetColor("_TextColor", text);
        material.SetColor("_PatternColor", pattern);
        material.SetFloat("_DotsPerMeter", ArenaTexturePainter.LedRows / WarehouseArenaLayout.BoardHeight);
        material.SetFloat("_Speed", speed);
        return material;
    }

    private static Material Transparent(string name, Color color, float smoothness)
    {
        Material material = Lit(name, color, smoothness);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_Cull", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3000;
        return material;
    }

    private static Material Get(string name, string shader)
    {
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            var fresh = new Material(Shader.Find(shader)) { name = name };
            EditorUtility.CopySerialized(fresh, material);
            Object.DestroyImmediate(fresh);
        }
        EditorUtility.SetDirty(material);
        return material;
    }
}
