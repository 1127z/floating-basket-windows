namespace FloatingBasket.Core;

public sealed class NetSimulation
{
    public const int Columns = 9;
    public const int Rows = 7;
    private const int ConstraintIterations = 5;
    private readonly Vec2[] _points = new Vec2[Columns * Rows];
    private readonly Vec2[] _previous = new Vec2[Columns * Rows];
    private readonly Vec2[] _rest = new Vec2[Columns * Rows];
    private readonly List<(int A, int B, double Length)> _constraints = [];

    public IReadOnlyList<Vec2> Points => _points;

    public NetSimulation()
    {
        Build();
        Reset();
    }

    public Vec2 Step(double dt, Vec2 ballCenter, double ballRadius, Vec2 ballVelocity)
    {
        var dt2 = dt * dt;
        for (var row = 1; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            var index = Index(column, row);
            var velocity = (_points[index] - _previous[index]) * 0.985;
            _previous[index] = _points[index];
            _points[index] += velocity + new Vec2(0, 150) * dt2;
        }

        var reaction = Vec2.Zero;
        for (var iteration = 0; iteration < ConstraintIterations; iteration++)
        {
            foreach (var constraint in _constraints)
                SolveConstraint(constraint);
            PinTopRow();
        }

        for (var row = 1; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            var isSideCord = column == 0 || column == Columns - 1;
            if (!isSideCord) continue;
            var index = Index(column, row);
            var delta = _points[index] - ballCenter;
            var minimum = ballRadius + 2.2;
            if (delta.Length <= 0 || delta.Length >= minimum) continue;
            var correction = delta.Normalized * (minimum - delta.Length) * 0.38;
            _points[index] += correction;
            _previous[index] += correction * 0.82;
            reaction -= correction * 2.2;
        }

        var maximumReaction = Math.Min(90, ballVelocity.Length * 0.11 + 18);
        if (reaction.Length > maximumReaction)
            reaction = reaction.Normalized * maximumReaction;
        return reaction;
    }

    public void Reset()
    {
        Array.Copy(_rest, _points, _rest.Length);
        Array.Copy(_rest, _previous, _rest.Length);
    }

    private void Build()
    {
        for (var row = 0; row < Rows; row++)
        {
            var t = row / (double)(Rows - 1);
            var halfWidth = 49 + (28 - 49) * t;
            var y = 6 + 70 * t;
            for (var column = 0; column < Columns; column++)
            {
                var x = -halfWidth + 2 * halfWidth * column / (Columns - 1);
                _rest[Index(column, row)] = new Vec2(x, y);
            }
        }

        for (var row = 0; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            if (column + 1 < Columns) AddConstraint(column, row, column + 1, row);
            if (row + 1 < Rows) AddConstraint(column, row, column, row + 1);
            if (row + 1 < Rows && column + 1 < Columns) AddConstraint(column, row, column + 1, row + 1);
            if (row + 1 < Rows && column > 0) AddConstraint(column, row, column - 1, row + 1);
        }
    }

    private void AddConstraint(int ax, int ay, int bx, int by)
    {
        var a = Index(ax, ay);
        var b = Index(bx, by);
        _constraints.Add((a, b, (_rest[b] - _rest[a]).Length));
    }

    private void SolveConstraint((int A, int B, double Length) constraint)
    {
        var delta = _points[constraint.B] - _points[constraint.A];
        if (delta.Length <= 0) return;
        var correction = delta * ((delta.Length - constraint.Length) / delta.Length);
        var aPinned = constraint.A < Columns;
        var bPinned = constraint.B < Columns;
        if (!aPinned && !bPinned)
        {
            _points[constraint.A] += correction * 0.5;
            _points[constraint.B] -= correction * 0.5;
        }
        else if (!aPinned) _points[constraint.A] += correction;
        else if (!bPinned) _points[constraint.B] -= correction;
    }

    private void PinTopRow()
    {
        for (var column = 0; column < Columns; column++)
            _points[Index(column, 0)] = _rest[Index(column, 0)];
    }

    private static int Index(int column, int row) => row * Columns + column;
}
