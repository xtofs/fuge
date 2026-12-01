namespace fuge.Verification;

public static class DiagnosticCodes
{
    public const string DuplicateReturn = "FUGE-CFG-001";
    public const string MissingSuccessor = "FUGE-CFG-002";
    public const string UnassignedRead = "FUGE-CFG-003";
    public const string ReturnValueRequired = "FUGE-CFG-004";
    public const string UnexpectedReturnValue = "FUGE-CFG-005";

    public const string AssignmentTypeMismatch = "FUGE-TYPE-001";
    public const string OperandTypeMismatch = "FUGE-TYPE-002";
    public const string InvalidConversion = "FUGE-TYPE-003";
    public const string InvalidCall = "FUGE-TYPE-004";
    public const string NonSlotAddress = "FUGE-TYPE-005";
    public const string InvalidBranchCondition = "FUGE-TYPE-006";
    public const string DuplicateSwitchCase = "FUGE-TYPE-007";
    public const string ConstantOutOfRange = "FUGE-TYPE-008";
}
