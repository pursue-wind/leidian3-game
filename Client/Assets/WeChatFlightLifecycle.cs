#if MINIGAME_SUBPLATFORM_WEIXIN && !UNITY_EDITOR
using Leidian.Battle;
using UnityEngine;
using WeChatWASM;
internal static class WeChatFlightLifecycle
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bind()
    {
        WX.InitSDK(_=> WX.OnHide(signal=>{
            var battle=Object.FindObjectOfType<BattleController>();
            if(battle) battle.SetPaused(true);
        }));
    }
}
#endif
