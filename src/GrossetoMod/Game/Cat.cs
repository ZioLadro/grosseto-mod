using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;
using GrossetoMod.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>A cat in the world of this PC: body, voice and prompt. Somebody else decides where it goes.</summary>
internal sealed class Cat
{
    private readonly CatBody _body;
    private readonly AudioSource _voice;
    private readonly AudioClip _meow, _purr;
    private readonly UsePrompt _prompt;
    private Vector3 _last;
    private float _speed;

    public Cat(PetKind kind, Vector3 position, float yaw, string prompt, Action onUsed)
    {
        Kind = kind;
        _body = new CatBody(kind);
        Transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        _last = position;
        _meow = Sfx.Meow(kind == PetKind.Siamese);
        _purr = Sfx.Purr();
        _voice = Transform.gameObject.AddComponent<AudioSource>();
        _voice.playOnAwake = false;
        _voice.spatialBlend = 1f;
        _voice.minDistance = 2f;
        _voice.maxDistance = 25f;
        (_prompt, var box) = ReachBox.Add(Transform, new Vector3(0f, 0.17f, 0.02f), new Vector3(0.26f, 0.36f, 0.6f), prompt, 3f, null, onUsed);
        // A cat never blocks the way.
        GameApi.IgnorePlayer(box);
    }

    public PetKind Kind { get; }
    public PetPose Pose { get; private set; }
    public int Meows { get; private set; }
    public Transform Transform => _body.Root.transform;
    public bool Alive => _body.Root != null;

    public void SetPrompt(string text) => _prompt.SetText(text);

    public void Animate(PetPose pose)
    {
        if (pose == PetPose.Petted && Pose != PetPose.Petted) _voice.PlayOneShot(_purr, 0.7f * GameApi.MasterVolume);
        Pose = pose;
        if (Time.deltaTime <= 0f) return;
        var now = Transform.position;
        var step = now - _last;
        step.y = 0f;
        _last = now;
        // Longer jumps are teleports, not strides.
        var speed = step.magnitude > 1.5f ? 0f : step.magnitude / Time.deltaTime;
        _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-12f * Time.deltaTime));
        _body.Animate(pose, _speed, Time.deltaTime);
    }

    public void Meow()
    {
        Meows++;
        _voice.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
        _voice.PlayOneShot(_meow, 0.8f * GameApi.MasterVolume);
    }

    public void Destroy()
    {
        foreach (var clip in new[] { _meow, _purr })
            if (clip != null) Object.Destroy(clip);
        _body.Destroy();
    }
}
