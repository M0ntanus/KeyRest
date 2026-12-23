// Portable, deterministic tests of the same gate and batch code as the filter.
// No device handles, input injection, hooks, drivers or system settings.
#include "../Gate.h"

#define CHECK(condition) do { if (!(condition)) return __LINE__; } while (0)
static unsigned long delivered;
static int corrupt;
static unsigned char token;
static unsigned char block[256];

static void Upper(void *context, void *begin, void *end, void *out)
{
    if (context != &token || begin != block || end != block + 256)
        corrupt = 1;
    ++delivered;
    // Simulate an upper driver that accepts only part of the batch.
    *(unsigned long *)out += 3;
}

static int CheckBatch(KR_GATE *gate, unsigned long long now, int shouldBlock)
{
    const unsigned long before = delivered;
    unsigned long accepted = 7;
    KrBatch(KrBlocking(gate, now), 256, Upper, &token, block, block + 256, &accepted);
    return !corrupt && accepted == (shouldBlock ? 263u : 10u) &&
        delivered == before + (shouldBlock ? 0u : 1u);
}

#ifdef _WIN32
__declspec(dllexport)
#endif
int VerifyGate(void)
{
    KR_CLIENT tray = {0}, second = {0};
    KR_GATE gate = {0};
    unsigned long long now = 101;
    CHECK(CheckBatch(&gate, now, 0));
    CHECK(!KrArm(&gate, &tray, now));
    gate.Attached = 3;
    gate.Connected = 2;
    CHECK(!KrArm(&gate, &tray, now));
    gate.Connected = 3;
    CHECK(KrArm(&gate, &tray, now));
    CHECK(CheckBatch(&gate, now, 1));
    CHECK(!KrArm(&gate, &second, now));
    CHECK(!KrRenew(&gate, &second, now));
    KrRelease(&gate, &second);
    CHECK(KrBlocking(&gate, now));

    // 24 simulated hours. A heartbeat every 400 ms; arbitrary batch data never
    // influences the decision. This includes 20 s, one hour and midnight.
    for (unsigned int i = 0; i < 216000; ++i) {
        block[i % sizeof(block)] = (unsigned char)(i >> 7);
        now += 4000000ULL;
        CHECK(CheckBatch(&gate, now, 1));
        CHECK(KrRenew(&gate, &tray, now));
    }
    CHECK(now == 101ULL + 864000000000ULL);
    KrRelease(&gate, &tray);
    CHECK(CheckBatch(&gate, now, 0));
    CHECK(!KrRenew(&gate, &tray, now));
    CHECK(KrArm(&gate, &tray, now));

    // A stopped UI must release input even if a handle is still open.
    CHECK(CheckBatch(&gate, now + KR_LEASE_TICKS - 1, 1));
    CHECK(CheckBatch(&gate, now + KR_LEASE_TICKS, 0));
    CHECK(!KrRenew(&gate, &tray, now + KR_LEASE_TICKS));
    now += KR_LEASE_TICKS * 2;
    CHECK(!KrRenew(&gate, &tray, now));
    CHECK(KrArm(&gate, &tray, now));
    KrClose(&gate, &tray);
    CHECK(CheckBatch(&gate, now, 0));
    CHECK(!KrRenew(&gate, &tray, now));
    CHECK(!KrArm(&gate, &tray, now));
    CHECK(KrArm(&gate, &second, now));
    KrClose(&gate, &tray);
    CHECK(CheckBatch(&gate, now, 1));

    // New connections share the existing gate. A lost last keyboard or
    // system power transition must not leave a lease for the next session.
    ++gate.Attached;
    ++gate.Connected;
    CHECK(CheckBatch(&gate, now, 1));
    KrDetach(&gate, 1);
    CHECK(CheckBatch(&gate, now, 1));
    KrOpenGate(&gate);
    CHECK(!KrRenew(&gate, &second, now));
    CHECK(CheckBatch(&gate, now, 0));
    CHECK(KrArm(&gate, &second, now));
    KrDetach(&gate, 1);
    KrDetach(&gate, 1);
    KrDetach(&gate, 1);
    CHECK(!gate.Connected && !gate.Attached && !gate.Owner);
    gate.Connected = gate.Attached = 1;
    CHECK(CheckBatch(&gate, now, 0));
    CHECK(!KrArm(&gate, &second, ~0ULL));
    CHECK(KrArm(&gate, &second, now));
    CHECK(!KrRenew(&gate, &second, ~0ULL));
    CHECK(CheckBatch(&gate, now, 0));
    return 0;
}

#ifndef KR_TEST_LIBRARY
int main(void) { return VerifyGate(); }
#endif
