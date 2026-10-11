using DG.Tweening;
using UnityEngine;

/// <summary>
/// Fades a menu panel in and pops it from slightly smaller when it is shown. Showing and hiding stay with the game
/// code (SetActive); this only animates the entrance. Disabled, or with Feel.Enabled off, the panel sits at full
/// alpha and rest scale. Runs on unscaled time (pause and game over stop time).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class PanelFeel : MonoBehaviour
{
    private CanvasGroup _group;
    private Vector3 _rest;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _rest = transform.localScale;
    }

    private void OnEnable()
    {
        Rest();
        if (!Feel.Enabled) return;

        _group.alpha = 0f;
        _group.DOFade(1f, 0.2f).SetUpdate(true).SetId(Feel.TweenId);
        transform.localScale = _rest * 0.85f;
        transform.DOScale(_rest, 0.25f).SetEase(Ease.OutBack).SetUpdate(true).SetId(Feel.TweenId);
    }

    private void OnDisable() => Rest();

    private void Rest()
    {
        _group.DOKill();
        _group.alpha = 1f;
        transform.DOKill();
        transform.localScale = _rest;
    }
}
