using System.Security.Cryptography;
using System.Text;

namespace Selfcraft.Core.Net;

/// <summary>
/// Der geheime Schlüssel eines Spiels (ECDSA P-256). Beim ersten Beitritt merkt sich der Server den öffentlichen Teil zum Namen; wer später unter diesem
/// Namen kommt, muss eine Zufallszahl damit unterschreiben. Der private Teil verlässt den Rechner nie und steht in keinem Protokoll.
/// </summary>
public sealed class ClientIdentity
{
    private readonly ECDsa _key;

    private ClientIdentity(ECDsa key)
    {
        _key = key;
        PublicKey = key.ExportSubjectPublicKeyInfo();
    }

    public byte[] PublicKey { get; }

    public static ClientIdentity Create() => new(ECDsa.Create(ECCurve.NamedCurves.nistP256));

    private static ClientIdentity? _throwaway;

    /// <summary>Für Tests und den Probelauf: ein Schlüssel nur für diesen Lauf, der nirgends steht.</summary>
    public static ClientIdentity Throwaway => _throwaway ??= Create();

    /// <summary>
    /// Der Schlüssel aus <paramref name="path"/>; gibt es die Datei nicht, entsteht ein neuer. Eine unlesbare Datei wird nicht überschrieben, sondern zur
    /// Seite gelegt („.defekt“).
    /// </summary>
    public static ClientIdentity LoadOrCreate(string path)
    {
        if (File.Exists(path))
        {
            try
            {
                var key = ECDsa.Create();
                key.ImportPkcs8PrivateKey(Convert.FromBase64String(File.ReadAllText(path).Trim()), out _);
                if (key.KeySize == 256) return new ClientIdentity(key);
            }
            catch (Exception e) when (e is FormatException or CryptographicException) { /* unlesbar */ }
            File.Move(path, path + ".defekt", overwrite: true);
        }
        var fresh = Create();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path + ".neu", Convert.ToBase64String(fresh._key.ExportPkcs8PrivateKey()));
        File.Move(path + ".neu", path, overwrite: true);
        return fresh;
    }

    public byte[] Sign(byte[] nonce, string name) => _key.SignData(Transcript(nonce, name), HashAlgorithmName.SHA256);

    private static byte[] Transcript(byte[] nonce, string name) => [.. Encoding.UTF8.GetBytes("selfcraft-identity\n" + name.ToLowerInvariant() + "\n"), .. nonce];

    /// <summary>Stimmt die Unterschrift? Zurück kommt der Schlüssel in fester Schreibweise (base64), sonst null.</summary>
    public static string? Verify(byte[] publicKey, byte[] nonce, string name, byte[] signature)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKey, out int read);
            if (read != publicKey.Length || key.KeySize != 256) return null;
            return key.VerifyData(Transcript(nonce, name), signature, HashAlgorithmName.SHA256)
                ? Convert.ToBase64String(key.ExportSubjectPublicKeyInfo())
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
