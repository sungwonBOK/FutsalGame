using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>광선이 닿은 얼굴의 한 곳.</summary>
public readonly struct FaceGrab
{
    /// <summary>변형 전 얼굴에서의 위치(머리 뼈 기준).</summary>
    public readonly Vector3 Rest;
    public readonly Vector3 World;
    public readonly bool OnEye;

    public FaceGrab(Vector3 rest, Vector3 world, bool onEye)
    {
        Rest = rest;
        World = world;
        OnEye = onEye;
    }
}

/// <summary>화면에 보이는 얼굴(자세와 변형이 모두 적용된 모양)에서 마우스가 가리킨 곳을 찾는다.</summary>
public sealed class FaceSurfacePicker : IDisposable
{
    private readonly SkinnedMeshRenderer skin;
    private readonly FaceSculptSurface surface;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly Mesh pose = new Mesh { hideFlags = HideFlags.HideAndDontSave };

    public FaceSurfacePicker(SkinnedMeshRenderer skin, FaceSculptSurface surface)
    {
        this.skin = skin;
        this.surface = surface;
    }

    public bool TryPick(Ray worldRay, out FaceGrab grab)
    {
        skin.BakeMesh(pose, true);
        pose.GetVertices(vertices);
        Matrix4x4 toLocal = skin.transform.worldToLocalMatrix;
        Vector3 origin = toLocal.MultiplyPoint3x4(worldRay.origin), direction = toLocal.MultiplyVector(worldRay.direction);

        int[] triangles = surface.Triangles;
        int nearest = -1;
        float distance = float.PositiveInfinity;
        Vector3 share = Vector3.zero;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            if (Hit(origin, direction, vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]],
                    out float t, out Vector3 barycentric) && t < distance)
            {
                nearest = i;
                distance = t;
                share = barycentric;
            }
        }

        grab = default;
        if (nearest < 0)
            return false;
        Vector3 rest = surface.RestPoint(triangles[nearest], triangles[nearest + 1], triangles[nearest + 2], share, out bool onEye);
        grab = new FaceGrab(rest, worldRay.origin + worldRay.direction * distance, onEye);
        return true;
    }

    private static bool Hit(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float t, out Vector3 share)
    {
        t = 0f;
        share = Vector3.zero;
        Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(direction, ac);
        float facing = Vector3.Dot(ab, p);
        if (Mathf.Abs(facing) < 1e-14f)
            return false;
        Vector3 s = origin - a;
        float u = Vector3.Dot(s, p) / facing;
        Vector3 q = Vector3.Cross(s, ab);
        float v = Vector3.Dot(direction, q) / facing;
        if (u < 0f || v < 0f || u + v > 1f)
            return false;
        t = Vector3.Dot(ac, q) / facing;
        share = new Vector3(1f - u - v, u, v);
        return t > 0f;
    }

    public void Dispose()
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(pose);
        else UnityEngine.Object.DestroyImmediate(pose);
    }
}
