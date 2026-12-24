using System;
using System.Collections.Generic;
using System.Linq;

namespace Dreams.Controls
{
    /// <summary>
    /// Whose turn it is: what was chosen first goes first, until another order is made in the list.
    /// It can be changed on the way too; only what has already begun is out of it.
    /// </summary>
    public sealed class Turns<T> where T : class
    {
        private readonly Func<T, Step> _step;
        private readonly List<T> _chosen = new List<T>();
        private List<T> _wait;
        private StepList _open;

        public Turns(Func<T, Step> step) => _step = step;

        /// <summary>In the order in which they will go.</summary>
        public IReadOnlyList<T> Chosen => _chosen;
        /// <summary>How many still wait while it works.</summary>
        public int Left => _wait?.Count ?? 0;

        /// <summary>Takes in what is chosen now: the new ones go to the end.</summary>
        public void Keep(IReadOnlyCollection<T> chosen)
        {
            _chosen.RemoveAll(x => !chosen.Contains(x));
            _chosen.AddRange(chosen.Except(_chosen).ToList());
            _wait?.RemoveAll(x => !chosen.Contains(x));
        }

        /// <summary>The list of these, to put in order. While it works it is the list of those that wait.</summary>
        public StepList List(Func<T, bool> which = null)
        {
            var order = _wait ?? _chosen;
            var list = new StepList(order.Where(x => which == null || which(x)).Select(x => { var step = _step(x); step.Of = x; return step; }).ToList(), true);
            list.Sorted += steps =>
            {
                // The others keep their places
                var now = steps.Select(s => (T)s.Of).Where(order.Contains).ToList();
                var places = Enumerable.Range(0, order.Count).Where(i => now.Contains(order[i])).ToList();
                for (int i = 0; i < places.Count; i++) order[places[i]] = now[i];
            };
            return _open = list;
        }

        public void Start(IEnumerable<T> these) => _wait = these.ToList();

        /// <summary>The next one, which then waits no more.</summary>
        public T Next()
        {
            if (Left == 0) return null;
            var next = _wait[0];
            _wait.RemoveAt(0);
            _open?.Take(next);
            return next;
        }

        /// <summary>Those that never had their turn.</summary>
        public List<T> End()
        {
            var left = _wait ?? new List<T>();
            _wait = null;
            return left;
        }
    }
}
