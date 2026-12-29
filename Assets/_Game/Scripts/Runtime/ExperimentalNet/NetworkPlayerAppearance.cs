using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 내 캐릭터의 외형을 모든 플레이어에게 전달한다. 소유자가 스폰 때 한 번 쓰고, 나중에 들어온 사람도 같은 값을 받는다.
/// 외형은 표현일 뿐이므로 서버가 검증하지 않고, 받는 쪽이 범위를 벗어난 값을 걸러낸다.
/// </summary>
public sealed class NetworkPlayerAppearance : NetworkBehaviour
{
    private struct Payload : INetworkSerializable, IEquatable<Payload>
    {
        public FixedList4096Bytes<byte> Bytes;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            ushort length = (ushort)Bytes.Length;
            serializer.SerializeValue(ref length);
            if (length > CharacterAppearance.MaxEncodedLength)
                throw new OverflowException("Appearance data is too long.");
            if (serializer.IsReader)
                Bytes.Length = length;
            for (int i = 0; i < length; i++)
            {
                byte value = Bytes[i];
                serializer.SerializeValue(ref value);
                Bytes[i] = value;
            }
        }

        public bool Equals(Payload other) => Bytes.Equals(other.Bytes);
    }

    private readonly NetworkVariable<Payload> appearance = new NetworkVariable<Payload>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private CharacterAppearanceView view;

    private void Awake() => view = GetComponentInChildren<CharacterAppearanceView>();

    public override void OnNetworkSpawn()
    {
        appearance.OnValueChanged += HandleChanged;
        // AI도 서버 소유이므로 사람이 조종하는 선수(PlayerObject)인지로 구분한다.
        if (IsOwner && NetworkObject.IsPlayerObject)
        {
            var payload = new Payload();
            foreach (byte value in AppearanceStorage.Load().Encode())
                payload.Bytes.Add(value);
            appearance.Value = payload;
        }
        Show(appearance.Value);
    }

    public override void OnNetworkDespawn() => appearance.OnValueChanged -= HandleChanged;

    private void HandleChanged(Payload previous, Payload current) => Show(current);

    private void Show(Payload payload)
    {
        if (view == null)
            return;

        var data = new byte[payload.Bytes.Length];
        for (int i = 0; i < data.Length; i++)
            data[i] = payload.Bytes[i];

        // 아직 값이 오지 않은 사람과 AI는 서로 구분되도록 준비된 얼굴 중 하나를 쓴다.
        if (!CharacterAppearance.TryDecode(data, out CharacterAppearance received))
            received = AppearancePresets.CreateStarter((int)(NetworkObjectId % (ulong)AppearancePresets.StarterCount));
        view.Apply(received);
    }
}
