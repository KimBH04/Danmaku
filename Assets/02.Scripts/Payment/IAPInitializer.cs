using UnityEngine;

/// <summary>
/// Title 씬에서 로그인한 계정으로 <see cref="DummyIAP"/>를 초기화합니다 (보유 상품 복원).<br/>
/// 다른 계정으로 다시 로그인했을 때만 다시 불러옵니다.
/// </summary>
public class IAPInitializer : MonoBehaviour
{
    private static string initializedUid;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => initializedUid = null;

    private void Start()
    {
        if (string.IsNullOrEmpty(AuthManager.UID) || initializedUid == AuthManager.UID)
            return;

        initializedUid = AuthManager.UID;
        DummyIAP.Init(AuthManager.UID, AuthManager.IdToken, null);
    }
}
