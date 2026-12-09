using Obfuz;
using Obfuz.EncryptionVM;
using UnityEngine;
using UnityEngine.Scripting;

[Preserve]
[ObfuzIgnore(ObfuzScope.All)]
internal static class ObfuzBootstrap
{
    [Preserve]
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void SetUpStaticSecretKey()
    {
        var keyAsset = Resources.Load<TextAsset>("Obfuz/defaultStaticSecretKey");
        if (keyAsset != null)
        {
            EncryptionService<DefaultStaticEncryptionScope>.Encryptor =
                new GeneratedEncryptionVirtualMachine(keyAsset.bytes);
        }
    }
}
