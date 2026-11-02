using STTypes;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Builds <see cref="TST3DMatrix"/> values (basis vectors are columns, vT is the origin).
/// </summary>
public static class Matrices
{
    /// <summary>
    /// Global axes placed at the given point: a shift without rotation. D is the homogeneous
    /// [4,4] term and has to be 1 for a valid placement.
    /// </summary>
    public static TST3DMatrix AxesAt(double x, double y, double z) => new()
    {
        vX = new TST3DPoint { X = 1, Y = 0, Z = 0 },
        vY = new TST3DPoint { X = 0, Y = 1, Z = 0 },
        vZ = new TST3DPoint { X = 0, Y = 0, Z = 1 },
        vT = new TST3DPoint { X = x, Y = y, Z = z },
        D = 1
    };
}
