using System;
using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>Cache symmetric conduit links until a conduit changes. The source may move each tick.</summary>
    public sealed class QiGridModel
    {
        private readonly List<Vector3> _points = new();
        private readonly List<float> _radii = new();
        private readonly List<float> _ranges = new();
        private readonly List<List<int>> _edges = new();
        private int[] _parents = Array.Empty<int>();
        private bool[] _powered = Array.Empty<bool>();
        private int[] _links = Array.Empty<int>();
        private readonly Queue<int> _queue = new();
        private bool _dirty;
        private int _count;
        public int Rebuilds { get; private set; }

        public void Set(int index, Vector3 point, float range, float machineRadius = 0)
        {
            if (index == _points.Count)
            {
                _points.Add(point);
                _radii.Add(0);
                _ranges.Add(range);
                _edges.Add(new List<int>());
                _dirty = true;
            }
            else if (_points[index] != point || _ranges[index] != range)
            {
                _points[index] = point;
                _ranges[index] = range;
                _dirty = true;
            }
            _radii[index] = machineRadius * machineRadius;
        }

        public bool Covers(Vector3 point)
        {
            for (int i = 0; i < _count; i++)
                if (_links[i] != -2 && (_points[i] - point).sqrMagnitude <= _radii[i]) return true;
            return false;
        }

        public void Connect(int count, Vector3 source, float range)
        {
            if (_dirty || count != _count) Rebuild(count);
            Array.Clear(_powered, 0, _count);
            _queue.Clear();
            for (int i = 0; i < _count; i++)
            {
                _links[i] = -2;
                if ((_points[i] - source).sqrMagnitude > range * range) continue;
                _links[i] = -1;
                _powered[Find(i)] = true;
                _queue.Enqueue(i);
            }
            // Keep a spanning tree for the existing visible beam links.
            while (_queue.Count > 0)
            {
                int i = _queue.Dequeue();
                foreach (int j in _edges[i])
                {
                    if (_links[j] != -2) continue;
                    _links[j] = i;
                    _powered[Find(j)] = true;
                    _queue.Enqueue(j);
                }
            }
        }

        public bool Connected(int i) => _powered[Find(i)];
        public int Link(int i) => _links[i];

        private int Find(int i)
        {
            while (i != _parents[i])
            {
                _parents[i] = _parents[_parents[i]];
                i = _parents[i];
            }
            return i;
        }

        private void Rebuild(int count)
        {
            _count = count;
            _dirty = false;
            Rebuilds++;
            if (_parents.Length < count)
            {
                _parents = new int[count];
                _powered = new bool[count];
                _links = new int[count];
            }
            for (int i = 0; i < count; i++)
            {
                _parents[i] = i;
                _edges[i].Clear();
            }
            for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
            {
                float d = (_points[i] - _points[j]).sqrMagnitude;
                bool forward = d <= _ranges[i] * _ranges[i];
                bool backward = d <= _ranges[j] * _ranges[j];
                if (forward) _edges[i].Add(j);
                if (backward) _edges[j].Add(i);
                // Mixed radii may be directional. Only merge mutually reachable nodes.
                if (forward && backward) _parents[Find(i)] = Find(j);
            }
        }
    }
}
