using Obfuz;
using Obfuz.EncryptionVM;
using UnityEngine;

internal static class ObfuzBootstrap
{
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
