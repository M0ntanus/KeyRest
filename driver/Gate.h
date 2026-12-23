// Shared with the native tests. The caller serializes transitions and queries.
// Time is monotonic interrupt time in 100 ns units, including time asleep.
#ifndef KEYREST_GATE_H
#define KEYREST_GATE_H

#define KR_LEASE_TICKS 20000000ULL
#define KR_PROTOCOL 0x4B520001u
#define KR_DEVICE_TYPE 0x8E40u
#define KR_FUNCTION_ARM     0x810u
#define KR_FUNCTION_RENEW   0x811u
#define KR_FUNCTION_RELEASE 0x812u
#define KR_FUNCTION_VERSION 0x813u
#define KR_CODE(fn) ((KR_DEVICE_TYPE << 16) | (2u << 14) | ((fn) << 2))
#define KR_ARM     KR_CODE(KR_FUNCTION_ARM)
#define KR_RENEW   KR_CODE(KR_FUNCTION_RENEW)
#define KR_RELEASE KR_CODE(KR_FUNCTION_RELEASE)
#define KR_VERSION KR_CODE(KR_FUNCTION_VERSION)

typedef struct KR_CLIENT {
    unsigned int Closing;
} KR_CLIENT;

typedef struct KR_GATE {
    KR_CLIENT *Owner;
    unsigned long long Deadline;
    unsigned int Attached;
    unsigned int Connected;
} KR_GATE;

// Same four opaque arguments as the Windows class service callback.
// There is deliberately no keyboard packet structure in this layer.
typedef void (*KR_DELIVER)(void *, void *, void *, void *);
static inline void KrBatch(int block, unsigned long count, KR_DELIVER next,
                           void *device, void *start, void *end, unsigned long *consumed)
{
    if (block)
        *consumed += count;
    else
        next(device, start, end, consumed);
}

static inline void KrOpenGate(KR_GATE *gate)
{
    gate->Deadline = 0;
    gate->Owner = 0;
}

static inline int KrBlocking(const KR_GATE *gate, unsigned long long now)
{
    return gate->Owner != 0 && gate->Connected != 0 && now < gate->Deadline;
}

static inline int KrArm(KR_GATE *gate, KR_CLIENT *client, unsigned long long now)
{
    if (!client || client->Closing || !gate->Connected || gate->Attached != gate->Connected)
        return 0;
    if (gate->Owner && gate->Owner != client)
        return 0;
    if (now > (~0ULL - KR_LEASE_TICKS))
        return 0;
    gate->Owner = client;
    gate->Deadline = now + KR_LEASE_TICKS;
    return 1;
}

static inline int KrRenew(KR_GATE *gate, KR_CLIENT *client, unsigned long long now)
{
    // A delayed heartbeat must never re-lock the keyboard after expiry.
    if (!client || gate->Owner != client)
        return 0;
    if (client->Closing || !KrBlocking(gate, now) || now > (~0ULL - KR_LEASE_TICKS)) {
        KrOpenGate(gate);
        return 0;
    }
    gate->Deadline = now + KR_LEASE_TICKS;
    return 1;
}

static inline void KrRelease(KR_GATE *gate, KR_CLIENT *client)
{
    if (client && gate->Owner == client)
        KrOpenGate(gate);
}

static inline int KrDispatch(KR_GATE *gate, KR_CLIENT *client, unsigned int code, unsigned long long now)
{
    if (!client || client->Closing)
        return 0;
    switch (code) {
        case KR_VERSION: return 1;
        case KR_ARM: return KrArm(gate, client, now);
        case KR_RENEW: return KrRenew(gate, client, now);
        case KR_RELEASE: KrRelease(gate, client); return 1;
        default: return 0;
    }
}

static inline void KrClose(KR_GATE *gate, KR_CLIENT *client)
{
    client->Closing = 1;
    KrRelease(gate, client);
}

static inline void KrDetach(KR_GATE *gate, int connected)
{
    if (connected && gate->Connected)
        --gate->Connected;
    if (gate->Attached)
        --gate->Attached;
    if (!gate->Connected)
        KrOpenGate(gate);
}
#endif
