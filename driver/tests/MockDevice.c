// Local test DLL only. No WDK calls or real device access.
#include "../Gate.h"
#define API __declspec(dllexport)
static KR_GATE gate;
static KR_CLIENT client;
static unsigned long long timeNow;

API void SimOpen(unsigned int count)
{
    KrOpenGate(&gate);
    gate.Attached = gate.Connected = count;
    client.Closing = 0;
    timeNow = 1;
}
API void SimAdvance(unsigned int milliseconds)
{
    timeNow += (unsigned long long)milliseconds * 10000;
}
API unsigned int SimCommand(unsigned int code)
{
    return KrDispatch(&gate, &client, code, timeNow) ? KR_PROTOCOL : 0;
}
API int SimActive(void)
{
    return KrBlocking(&gate, timeNow);
}
API void SimClose(void)
{
    KrClose(&gate, &client);
}
