; Unshipped analyzer release

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
MGEF0001 | MagicEF.Protocol | Error | Repository is missing
MGEF0002 | MagicEF.Protocol | Error | Repository interface is missing
MGEF0003 | MagicEF.Protocol | Error | Entity must be partial
MGEF0004 | MagicEF.Protocol | Error | Extension partial is missing
MGEF0005 | MagicEF.Protocol | Warning | Metadata class is missing
MGEF0006 | MagicEF.Protocol | Error | Repository base does not match
MGEF0007 | MagicEF.Protocol | Error | Repository interface does not match
MGEF1001 | MagicEF.Protocol | Error | Direct DbContext access bypasses the repository protocol
MGEF1002 | MagicEF.Protocol | Error | Direct SaveChanges bypasses the data session
