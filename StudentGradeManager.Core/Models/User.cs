using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudentGradeManager.Models;

public sealed class User
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public byte[] PasswordHash { get; set; } = [];

    [Required]
    public byte[] PasswordSalt { get; set; } = [];

    public byte[]? RecoveryCodeHash { get; set; }

    public byte[]? RecoveryCodeSalt { get; set; }

    public int RecoveryFailedAttempts { get; set; }

    public DateTime? RecoveryLockedUntilUtc { get; set; }

    public byte[]? PinHash { get; set; }

    public byte[]? PinSalt { get; set; }

    public int PinFailedAttempts { get; set; }

    public DateTime? PinLockedUntilUtc { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public bool HasRecoveryCode =>
        RecoveryCodeHash is { Length: > 0 } && RecoveryCodeSalt is { Length: > 0 };

    [NotMapped]
    public bool IsPinConfigured =>
        PinHash is { Length: > 0 } && PinSalt is { Length: > 0 };
}
