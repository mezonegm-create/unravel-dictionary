namespace Unravel.Core.Updates;

/// <summary>Public half of the ECDSA P-256 key that signs release update manifests
/// (tools/release/sign_manifest.py). The private half is kept offline by the maintainer.</summary>
public static class ManifestKey
{
    public const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEny5hC8OsdugfhmFWFABKkzDkk8icl72Fx7s1AvR5t4GE3xi3Ta8/i0DVeKS7qj3MZzOwTPxE8oWQ5Yxid9aaXw==";
}
