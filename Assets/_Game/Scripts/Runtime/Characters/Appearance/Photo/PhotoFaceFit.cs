using System;
using UnityEngine;

/// <summary>사진 속 얼굴과 기본 얼굴의 차이를 조절점 이동으로 바꾼다. 세부보다 비율을 맞추는 것이 목표다.</summary>
public sealed class PhotoFaceFit
{
    /// <summary>한 장의 정면 사진에서 읽은 깊이는 추정값이라 덜 믿는다.</summary>
    private const float DepthTrust = .6f;
    /// <summary>층마다 이동을 아끼는 정도. 클수록 덜 움직인다.</summary>
    private static readonly float[] Stiffness = { .25f, .5f, 1.6f };

    private readonly PhotoFaceAssets template;
    private readonly double[,] factor;

    public PhotoFaceFit(PhotoFaceAssets template)
    {
        this.template = template;
        factor = Factorize(template);
    }

    /// <summary>사진 좌표를 기본 얼굴의 머리 뼈 좌표에 겹친다.</summary>
    public PhotoAlignment Align(PhotoFace face)
    {
        var points = new Vector3[template.measured.Length];
        for (int i = 0; i < points.Length; i++)
            points[i] = ToHead(face.Landmarks[i]);
        return PhotoAlignment.Between(points, template.measured, template.weights);
    }

    /// <summary>사진은 오른쪽·아래·멀어지는 쪽이 양수이고, 마주 본 머리 뼈는 셋 다 반대다.</summary>
    public static Vector3 ToHead(Vector3 photo) => -photo;
    public static Vector2 ToPhoto(Vector3 head) => -head;

    /// <summary>사진에서 읽은 차이만으로 첫 얼굴을 만든다.</summary>
    public void Apply(PhotoFace face, PhotoAlignment alignment, FaceSculpt target)
    {
        var change = new Vector3[template.measured.Length];
        for (int i = 0; i < change.Length; i++)
            change[i] = alignment.Apply(ToHead(face.Landmarks[i])) - template.measured[i];
        Move(change, target);
    }

    /// <summary>지금 얼굴을 같은 각도로 찍어 읽은 것과 사진을 비교해, 아직 남은 차이만큼 더 움직인다.</summary>
    public void Refine(PhotoFace photo, PhotoFace current, FaceSculpt target)
    {
        PhotoAlignment wanted = Align(photo), shown = Align(current);
        var change = new Vector3[template.measured.Length];
        for (int i = 0; i < change.Length; i++)
            change[i] = wanted.Apply(ToHead(photo.Landmarks[i])) - shown.Apply(ToHead(current.Landmarks[i]));
        Move(change, target);
    }

    /// <summary>두 얼굴의 점이 평균 얼마나 떨어져 있는지(m). 깊이는 추정값이라 보지 않는다.</summary>
    public float Difference(PhotoFace a, PhotoFace b)
    {
        PhotoAlignment first = Align(a), second = Align(b);
        float sum = 0f, total = 0f;
        for (int i = 0; i < template.weights.Length; i++)
        {
            Vector2 gap = first.Apply(ToHead(a.Landmarks[i])) - second.Apply(ToHead(b.Landmarks[i]));
            sum += gap.magnitude * template.weights[i];
            total += template.weights[i];
        }
        return sum / total;
    }

    private void Move(Vector3[] change, FaceSculpt target)
    {
        int count = change.Length;
        for (int i = 0; i < count; i++)
            change[i].z *= DepthTrust;

        var pull = new double[FaceSculptLayout.Count, 3];
        for (int i = 0; i < count; i++)
        {
            if (template.weights[i] <= 0f)
                continue;
            for (int point = 0; point < FaceSculptLayout.Count; point++)
            {
                double share = FaceSculptLayout.Weight(point, template.rest[i]) * template.weights[i];
                if (share == 0)
                    continue;
                for (int axis = 0; axis < 3; axis++)
                    pull[point, axis] += share * change[i][axis];
            }
        }
        Solve(pull);
        for (int point = 0; point < FaceSculptLayout.Count; point++)
        {
            // 고개를 조금 돌린 사진에서 한쪽만 커지지 않도록 양쪽을 평균한다.
            int other = FaceSculptLayout.Mirror(point);
            target.SetOffset(point, target.GetOffset(point) + new Vector3((float)(pull[point, 0] - pull[other, 0]),
                (float)(pull[point, 1] + pull[other, 1]), (float)(pull[point, 2] + pull[other, 2])) * .5f);
        }
    }

    /// <summary>정규화한 최소제곱 식의 촐레스키 분해. 기본 얼굴만으로 정해지므로 한 번만 계산한다.</summary>
    private static double[,] Factorize(PhotoFaceAssets template)
    {
        int size = FaceSculptLayout.Count;
        var matrix = new double[size, size];
        var shares = new double[size];
        for (int i = 0; i < template.rest.Length; i++)
        {
            for (int point = 0; point < size; point++)
                shares[point] = FaceSculptLayout.Weight(point, template.rest[i]);
            for (int row = 0; row < size; row++)
                if (shares[row] != 0)
                    for (int column = 0; column <= row; column++)
                        matrix[row, column] += template.weights[i] * shares[row] * shares[column];
        }
        for (int point = 0; point < size; point++)
            matrix[point, point] += Stiffness[(int)FaceSculptLayout.Layer(point)];

        for (int row = 0; row < size; row++)
            for (int column = 0; column <= row; column++)
            {
                double sum = matrix[row, column];
                for (int k = 0; k < column; k++)
                    sum -= matrix[row, k] * matrix[column, k];
                matrix[row, column] = row == column ? Math.Sqrt(sum) : sum / matrix[column, column];
            }
        return matrix;
    }

    private void Solve(double[,] values)
    {
        int size = FaceSculptLayout.Count;
        for (int axis = 0; axis < 3; axis++)
        {
            for (int row = 0; row < size; row++)
            {
                for (int k = 0; k < row; k++)
                    values[row, axis] -= factor[row, k] * values[k, axis];
                values[row, axis] /= factor[row, row];
            }
            for (int row = size - 1; row >= 0; row--)
            {
                for (int k = row + 1; k < size; k++)
                    values[row, axis] -= factor[k, row] * values[k, axis];
                values[row, axis] /= factor[row, row];
            }
        }
    }
}
