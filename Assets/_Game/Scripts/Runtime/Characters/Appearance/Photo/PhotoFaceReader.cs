using System;
using Unity.InferenceEngine;
using UnityEngine;

/// <summary>사진에서 가장 크게 나온 얼굴 하나를 찾아 표면의 점과 머리카락·피부 영역을 읽는다. 모두 이 PC에서 계산한다.</summary>
public sealed class PhotoFaceReader : IDisposable
{
    private const int DetectorResolution = 128, LandmarkResolution = 256;
    private const float MinScore = .6f, MinPresence = .5f;

    private readonly Worker detector, landmarker, parts;

    public PhotoFaceReader(ModelAsset detectorModel, ModelAsset landmarkModel, ModelAsset partModel)
    {
        detector = new Worker(ModelLoader.Load(detectorModel), BackendType.CPU);
        landmarker = new Worker(ModelLoader.Load(landmarkModel), BackendType.CPU);
        parts = new Worker(ModelLoader.Load(partModel), BackendType.CPU);
    }

    /// <returns>얼굴을 찾지 못하면 null.</returns>
    public PhotoFace Read(PhotoPixels photo)
    {
        if (!TryDetect(photo, out PhotoCrop crop))
            return null;
        // 첫 결과로 얼굴을 더 정확히 잘라 한 번 더 읽는다.
        Vector3[] landmarks = null;
        for (int pass = 0; pass < 2; pass++)
        {
            landmarks = ReadLandmarks(photo, crop);
            if (landmarks == null)
                return null;
            crop = CropAround(landmarks, 1.5f, 0f);
        }
        PhotoCrop partCrop = CropAround(landmarks, 2.6f, .12f);
        return new PhotoFace(photo, landmarks, partCrop, ReadParts(photo, partCrop));
    }

    private bool TryDetect(PhotoPixels photo, out PhotoCrop crop)
    {
        var whole = new PhotoCrop(new Vector2(photo.Width, photo.Height) * .5f, Mathf.Max(photo.Width, photo.Height), 0f);
        Run(detector, whole.Read(photo, DetectorResolution, -1f, 1f), DetectorResolution);
        float[] boxes = Output(detector, "regressors"), scores = Output(detector, "classificators");

        crop = default;
        float best = 0f;
        for (int i = 0; i < scores.Length; i++)
        {
            float score = 1f / (1f + Mathf.Exp(-Mathf.Clamp(scores[i], -80f, 80f)));
            int at = i * 16;
            float size = Mathf.Max(boxes[at + 2], boxes[at + 3]) / DetectorResolution;
            if (score < MinScore || score * size <= best)
                continue;
            best = score * size;
            Vector2 anchor = Anchor(i);
            Vector2 center = whole.ToPhoto(anchor + new Vector2(boxes[at], boxes[at + 1]) / DetectorResolution);
            Vector2 eyes = new Vector2(boxes[at + 6] - boxes[at + 4], boxes[at + 7] - boxes[at + 5]);
            crop = new PhotoCrop(center, size * whole.Size * 1.5f, Mathf.Atan2(eyes.y, eyes.x));
        }
        return best > 0f;
    }

    /// <summary>탐지 모델이 정해 둔 후보 자리. 16x16칸에 2개씩, 이어서 8x8칸에 6개씩 있다.</summary>
    private static Vector2 Anchor(int index)
    {
        const int fine = 16 * 16 * 2;
        int cells = index < fine ? 16 : 8, cell = index < fine ? index / 2 : (index - fine) / 6;
        return new Vector2(cell % cells + .5f, cell / cells + .5f) / cells;
    }

    private Vector3[] ReadLandmarks(PhotoPixels photo, PhotoCrop crop)
    {
        Run(landmarker, crop.Read(photo, LandmarkResolution, 0f, 1f), LandmarkResolution);
        if (Output(landmarker, "Identity_1")[0] < MinPresence)
            return null;
        float[] values = Output(landmarker, "Identity");
        var landmarks = new Vector3[PhotoFace.LandmarkCount];
        for (int i = 0; i < landmarks.Length; i++)
        {
            Vector2 position = crop.ToPhoto(new Vector2(values[i * 3], values[i * 3 + 1]) / LandmarkResolution);
            landmarks[i] = new Vector3(position.x, position.y, values[i * 3 + 2] / LandmarkResolution * crop.Size);
        }
        return landmarks;
    }

    private PhotoPart[] ReadParts(PhotoPixels photo, PhotoCrop crop)
    {
        Run(parts, crop.Read(photo, PhotoFace.PartResolution, -1f, 1f), PhotoFace.PartResolution);
        float[] scores = Output(parts, "Identity");
        var result = new PhotoPart[PhotoFace.PartResolution * PhotoFace.PartResolution];
        for (int i = 0; i < result.Length; i++)
        {
            int best = 0;
            for (int part = 1; part < 6; part++)
                if (scores[i * 6 + part] > scores[i * 6 + best])
                    best = part;
            result[i] = (PhotoPart)best;
        }
        return result;
    }

    /// <summary>두 눈이 수평이 되게 기울인, 얼굴을 감싸는 정사각형.</summary>
    /// <param name="raise">머리카락까지 담도록 위로 옮길 비율.</param>
    private static PhotoCrop CropAround(Vector3[] landmarks, float margin, float raise)
    {
        const int rightEye = 33, leftEye = 263;
        Vector2 eyes = landmarks[leftEye] - landmarks[rightEye];
        float angle = Mathf.Atan2(eyes.y, eyes.x);
        var upright = new PhotoCrop(Vector2.zero, 1f, angle);
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (Vector3 landmark in landmarks)
        {
            Vector2 position = upright.ToUnit(landmark);
            min = Vector2.Min(min, position);
            max = Vector2.Max(max, position);
        }
        float size = Mathf.Max(max.x - min.x, max.y - min.y);
        Vector2 center = upright.ToPhoto((min + max) * .5f - new Vector2(0f, raise * size));
        return new PhotoCrop(center, size * margin, angle);
    }

    private static void Run(Worker worker, float[] values, int resolution)
    {
        using var input = new Tensor<float>(new TensorShape(1, resolution, resolution, 3), values);
        worker.Schedule(input);
    }

    private static float[] Output(Worker worker, string name)
    {
        using Tensor<float> output = (worker.PeekOutput(name) as Tensor<float>).ReadbackAndClone();
        return output.DownloadToArray();
    }

    public void Dispose()
    {
        detector.Dispose();
        landmarker.Dispose();
        parts.Dispose();
    }
}
