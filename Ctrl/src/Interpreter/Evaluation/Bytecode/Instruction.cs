namespace Markwardt.ControlScript;

/// <summary>
/// One step of a compiled body.
/// </summary>
/// <param name="Code">What it does.</param>
/// <param name="A">Its first register, cell, iterator or target.</param>
/// <param name="B">Its second.</param>
/// <param name="C">Its third.</param>
/// <param name="Operand">The constant, name or syntax it needs.</param>
internal readonly record struct Instruction(OpCode Code, int A, int B, int C, object? Operand);
