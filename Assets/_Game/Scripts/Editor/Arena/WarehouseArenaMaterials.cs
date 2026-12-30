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
        Texture2D plaster = ArenaTexturePainter.Plaster(Folder + "Plaster.png", 0.45f);
        Texture2D grain = ArenaTexturePainter.GrainNormal(Folder + "GrainNormal.png");
        Texture2D corrugated = ArenaTexturePainter.CorrugatedNormal(Folder + "CorrugatedNormal.png");
        Texture2D sky = ArenaTexturePainter.Sky(Folder + "Sky.png");
        Texture2D led = ArenaTexturePainter.LedMask(Folder + "LedMask.png");

        Court = Lit("Court", Color.white, 1f);
        SmoothnessFromAlbedo(Court, court, Vector2.one);
        Court.SetTexture("_DetailNormalMap", grain);
        Court.SetTextureScale("_DetailAlbedoMap", new Vector2(72f, 36f));
        Court.SetFloat("_DetailNormalMapScale", 0.04f);
        Court.EnableKeyword("_DETAIL_MULX2");

        Line = Lit("Line", new Color(0.93f, 0.94f, 0.92f), 0.45f);
        Apron = Textured("Apron", new Color(0.30f, 0.33f, 0.42f), plaster, 0.16f, 1f);
        StandConcrete = Textured("StandConcrete", new Color(0.42f, 0.45f, 0.53f), plaster, 0.3f, 0.6f);
        Wall = Textured("Wall", new Color(0.80f, 0.87f, 0.97f), plaster, 0.12f, 0.5f);
        Bump(Wall, corrugated, Vector2.one, 0.8f);
        Dado = Textured("Dado", new Color(0.10f, 0.14f, 0.27f), plaster, 0.2f, 0.9f);
        Roof = Textured("Roof", new Color(0.80f, 0.83f, 0.87f), plaster, 0.12f, 0.5f);
        Bump(Roof, corrugated, Vector2.one, 0.8f);
        MuralWest = Mural("MuralWest", true);
        MuralEast = Mural("MuralEast", false);
        Shutter = Lit("Shutter", new Color(0.52f, 0.58f, 0.68f), 0.5f);
        Steel = Lit("Steel", new Color(0.09f, 0.13f, 0.24f), 0.5f);

        Window = Emissive("Window", Color.white, 1.05f, sky, new Vector2(1f / 29f, 1f / 14f));
        Skylight = Emissive("Skylight", Color.white, 1.35f, sky, new Vector2(1f / 24f, 1f / 14f));
        LightStrip = Emissive("LightStrip", new Color(1f, 0.96f, 0.88f), 3.2f);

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

    private static Material Mural(string name, bool blue)
    {
        Texture2D art = ArenaTexturePainter.Mural(Folder + name + ".png", blue);
        Material material = Lit(name, Color.white, 0.25f);
        material.SetTexture("_BaseMap", art);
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

    private static Material Textured(string name, Color color, Texture2D texture, float tilesPerMeter, float smoothness)
    {
        Material material = Lit(name, color, smoothness);
        SmoothnessFromAlbedo(material, texture, Vector2.one * tilesPerMeter);
        return material;
    }

    private static void SmoothnessFromAlbedo(Material material, Texture2D texture, Vector2 tiling)
    {
        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", tiling);
        material.SetFloat("_SmoothnessTextureChannel", 1f);
        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
    }

    /// <summary>Lit은 바탕과 요철이 같은 타일링을 쓰므로, 요철은 1m 간격의 detail 자리에 넣는다.</summary>
    private static void Bump(Material material, Texture2D normal, Vector2 tilesPerMeter, float strength)
    {
        material.SetTexture("_DetailNormalMap", normal);
        material.SetTextureScale("_DetailAlbedoMap", tilesPerMeter);
        material.SetFloat("_DetailNormalMapScale", strength);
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
        material.SetFloat("_DotsPerMeter", 32f / WarehouseArenaLayout.BoardHeight);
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
        material.shader = Shader.Find(shader);
        EditorUtility.SetDirty(material);
        return material;
    }
}
