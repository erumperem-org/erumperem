using System.Collections;
using UnityEngine;
using DG.Tweening;

public abstract class UiEffectSO : ScriptableObject
{
    public abstract IEnumerator Execute(MonoBehaviour context);

    protected static void KillTransformTweens(MonoBehaviour context)
    {
        context.transform.DOKill();
    }

    protected static Tween LinkTweenToContext(MonoBehaviour context, Tween tween)
    {
        // Efeitos de UI rodam em tempo real para continuarem funcionando com o jogo pausado (Time.timeScale = 0).
        return tween.SetLink(context.gameObject).SetUpdate(true);
    }
}
