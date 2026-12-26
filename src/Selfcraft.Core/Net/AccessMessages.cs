using System.Security.Cryptography;
using System.Text;

namespace Selfcraft.Core.Net;

/// <summary>
/// Passwort beim Beitreten. Es geht nie über das Netz: Der Server schickt ein Salz und eine Zufallszahl, das Spiel antwortet mit einem HMAC über beides
/// und den Namen, mit einem Schlüssel aus Passwort und Salz. Wer mitliest, sieht nur die Antwort, und die gilt für keine zweite Anmeldung. Die Ableitung
/// des Schlüssels ist mit Absicht langsam, damit sich ein mitgelesenes Paar nicht schnell durchprobieren lässt; der Server rechnet sie einmal je Passwort.
/// Die Verbindung selbst ist nicht verschlüsselt: Das Passwort regelt nur, wer hereinkommt.
/// </summary>
public static class JoinPassword
{
    public const int SaltLength = 16, NonceLength = 32, ProofLength = 32;

    /// <summary>Länger wird ein Passwort nicht angenommen (Eingabefelder und Serverdatei).</summary>
    public const int MaxLength = 64;

    /// <summary>Steht fest und kommt nicht vom Server: Ein fremder Server darf das Spiel nicht beliebig lange rechnen lassen.</summary>
    private const int Rounds = 100_000;

    /// <summary>So wird es verglichen: ohne Leerzeichen am Rand, Umlaute auf jedem System gleich zusammengesetzt. Leer = kein Passwort.</summary>
    public static string Clean(string? password)
    {
        string text = (password ?? "").Trim().Normalize(NormalizationForm.FormC);
        return text.Length > MaxLength ? text[..MaxLength] : text;
    }

    public static byte[] Key(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Clean(password)), salt, Rounds, HashAlgorithmName.SHA256, 32);

    /// <summary>Die Antwort auf die Frage des Servers.</summary>
    public static byte[] Proof(byte[] key, byte[] nonce, string playerName)
    {
        byte[] asked = [.. "Selfcraft Beitritt"u8, .. nonce, .. Encoding.UTF8.GetBytes(playerName)];
        return HMACSHA256.HashData(key, asked);
    }
}

/// <summary>Server an Spiel, gleich nach der Anmeldung: Diese Welt verlangt ein Passwort.</summary>
public sealed record PasswordChallengeMsg(byte[] Salt, byte[] Nonce) : IMessage
{
    public MessageType Type => MessageType.PasswordChallenge;
    public void Write(BinaryWriter w) { w.Write(Salt); w.Write(Nonce); }

    public static PasswordChallengeMsg Read(BinaryReader r) => new(Exactly(r, JoinPassword.SaltLength), Exactly(r, JoinPassword.NonceLength));

    internal static byte[] Exactly(BinaryReader r, int length) =>
        r.ReadBytes(length) is var bytes && bytes.Length == length ? bytes : throw new InvalidDataException("Anmeldung: Daten zu kurz");
}

/// <summary>Spiel an Server: die Antwort (<see cref="JoinPassword.Proof"/>).</summary>
public sealed record PasswordAnswerMsg(byte[] Proof) : IMessage
{
    public MessageType Type => MessageType.PasswordAnswer;
    public void Write(BinaryWriter w) => w.Write(Proof);
    public static PasswordAnswerMsg Read(BinaryReader r) => new(PasswordChallengeMsg.Exactly(r, JoinPassword.ProofLength));
}
