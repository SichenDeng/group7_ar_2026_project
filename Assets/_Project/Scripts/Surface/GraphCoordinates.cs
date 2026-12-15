using UnityEngine;

namespace ARFunctionLab
{
    public enum SurfaceAxis
    {
        X,
        Y,
        Z
    }

    public static class GraphCoordinates
    {
        public static Vector3 ToUnity(double x, double y, double z)
        {
            return new Vector3((float)x, (float)z, (float)y);
        }

        public static Vector3 ToMath(Vector3 position)
        {
            return new Vector3(position.x, position.z, position.y);
        }

        public static char Symbol(SurfaceAxis axis)
        {
            if (axis == SurfaceAxis.X) return 'x';
            if (axis == SurfaceAxis.Y) return 'y';
            return 'z';
        }

        public static Vector3 AxisVector(SurfaceAxis axis)
        {
            if (axis == SurfaceAxis.X) return Vector3.right;
            if (axis == SurfaceAxis.Y) return Vector3.forward;
            return Vector3.up;
        }

        public static double Coordinate(Vector3 mathPoint, SurfaceAxis axis)
        {
            if (axis == SurfaceAxis.X) return mathPoint.x;
            if (axis == SurfaceAxis.Y) return mathPoint.y;
            return mathPoint.z;
        }

        public static void SetCoordinate(
            ref double x, ref double y, ref double z, SurfaceAxis axis, double value)
        {
            if (axis == SurfaceAxis.X) x = value;
            else if (axis == SurfaceAxis.Y) y = value;
            else z = value;
        }

        public static void IndependentAxes(
            SurfaceAxis dependent, out SurfaceAxis first, out SurfaceAxis second)
        {
            if (dependent == SurfaceAxis.X)
            {
                first = SurfaceAxis.Y;
                second = SurfaceAxis.Z;
            }
            else if (dependent == SurfaceAxis.Y)
            {
                first = SurfaceAxis.X;
                second = SurfaceAxis.Z;
            }
            else
            {
                first = SurfaceAxis.X;
                second = SurfaceAxis.Y;
            }
        }

        public static SurfaceAxis OtherIndependentAxis(SurfaceAxis dependent, SurfaceAxis one)
        {
            SurfaceAxis first;
            SurfaceAxis second;
            IndependentAxes(dependent, out first, out second);
            return one == first ? second : first;
        }
    }
}
