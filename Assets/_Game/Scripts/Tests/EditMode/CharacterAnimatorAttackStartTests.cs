using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CharacterAnimatorAttackStartTests
{
    private const float Step = 0.005f;

    [TestCase("PlayPunch", "Punch")]
    [TestCase("PlayCrossPunch", "CrossPunch")]
    [TestCase("PlaySlide", "Slide")]
    public void AnAttack_StartsAtOnceEvenWhileRunningBlendsToIdle(string playMethod, string stateName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/NetPlayer.prefab");
        GameObject model = Object.Instantiate(prefab.GetComponentInChildren<Animator>().gameObject);
        GameObject actor = new GameObject("Actor");
        try
        {
            model.transform.SetParent(actor.transform);
            Animator animator = model.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            CharacterAnimator characterAnimator = actor.AddComponent<CharacterAnimator>();
            typeof(CharacterAnimator).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(characterAnimator, null);

            animator.SetFloat("Speed", 6f);
            for (int i = 0; i < 100; i++) animator.Update(Step);
            animator.SetFloat("Speed", 0f);
            animator.Update(Step);
            Assume.That(animator.IsInTransition(0), Is.True);

            typeof(CharacterAnimator).GetMethod(playMethod, System.Type.EmptyTypes).Invoke(characterAnimator, null);
            animator.Update(Step);
            animator.Update(Step);

            AnimatorStateInfo current = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            Assert.That(current.IsName("Base Layer." + stateName), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(actor);
        }
    }
}
