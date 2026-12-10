using System;
using System.Collections.Generic;

namespace Leidian.Core
{
    public struct CircleBody
    {
        public int EntityId;
        public float X;
        public float Y;
        public float Radius;
    }

    /// <summary>
    /// Fixed-cell uniform spatial grid for high-density bullet-hell collision (F1.9).
    /// Avoids Unity Physics2D overhead and allocates zero GC per frame after warmup.
    /// </summary>
    public sealed class SpatialGrid2D
    {
        private readonly float _minX;
        private readonly float _minY;
        private readonly float _invCellSize;
        private readonly int _cols;
        private readonly int _rows;
        private readonly List<CircleBody>[] _cells;

        public SpatialGrid2D(float minX, float minY, float width, float height, float cellSize)
        {
            _minX = minX;
            _minY = minY;
            _invCellSize = 1.0f / cellSize;
            _cols = Math.Max(1, (int)Math.Ceiling(width / cellSize));
            _rows = Math.Max(1, (int)Math.Ceiling(height / cellSize));
            _cells = new List<CircleBody>[_cols * _rows];
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new List<CircleBody>(16);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i].Clear();
            }
        }

        public void Insert(CircleBody body)
        {
            int cx0 = ClampCol((int)Math.Floor((body.X - body.Radius - _minX) * _invCellSize));
            int cx1 = ClampCol((int)Math.Floor((body.X + body.Radius - _minX) * _invCellSize));
            int cy0 = ClampRow((int)Math.Floor((body.Y - body.Radius - _minY) * _invCellSize));
            int cy1 = ClampRow((int)Math.Floor((body.Y + body.Radius - _minY) * _invCellSize));

            for (int y = cy0; y <= cy1; y++)
            {
                int rowOffset = y * _cols;
                for (int x = cx0; x <= cx1; x++)
                {
                    _cells[rowOffset + x].Add(body);
                }
            }
        }

        public int QueryCircle(float x, float y, float radius, List<int> results)
        {
            results.Clear();
            int cx0 = ClampCol((int)Math.Floor((x - radius - _minX) * _invCellSize));
            int cx1 = ClampCol((int)Math.Floor((x + radius - _minX) * _invCellSize));
            int cy0 = ClampRow((int)Math.Floor((y - radius - _minY) * _invCellSize));
            int cy1 = ClampRow((int)Math.Floor((y + radius - _minY) * _invCellSize));

            for (int cy = cy0; cy <= cy1; cy++)
            {
                int rowOffset = cy * _cols;
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    List<CircleBody> bucket = _cells[rowOffset + cx];
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        CircleBody b = bucket[i];
                        float dx = b.X - x;
                        float dy = b.Y - y;
                        float rr = b.Radius + radius;
                        if (dx * dx + dy * dy <= rr * rr)
                        {
                            if (!results.Contains(b.EntityId))
                            {
                                results.Add(b.EntityId);
                            }
                        }
                    }
                }
            }
            return results.Count;
        }

        private int ClampCol(int c)
        {
            if (c < 0) return 0;
            if (c >= _cols) return _cols - 1;
            return c;
        }

        private int ClampRow(int r)
        {
            if (r < 0) return 0;
            if (r >= _rows) return _rows - 1;
            return r;
        }
    }
}
