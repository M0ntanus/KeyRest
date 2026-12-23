// KeyRest experimental keyboard class filter. No code in this project installs it.
// Kernel entry points, callbacks and state below must remain nonpageable.
#include <ntifs.h>
#include <wdf.h>
#include <ntddkbd.h>
#include <kbdmou.h>
#include <wdmsec.h>
#include "Gate.h"

#define KR_CONTROL(fn) CTL_CODE(KR_DEVICE_TYPE, (fn), METHOD_BUFFERED, FILE_WRITE_ACCESS)
C_ASSERT(KR_CONTROL(KR_FUNCTION_ARM) == KR_ARM);
C_ASSERT(KR_CONTROL(KR_FUNCTION_RENEW) == KR_RENEW);
C_ASSERT(KR_CONTROL(KR_FUNCTION_RELEASE) == KR_RELEASE);
C_ASSERT(KR_CONTROL(KR_FUNCTION_VERSION) == KR_VERSION);

typedef struct KR_NODE {
    CONNECT_DATA Upper;
    BOOLEAN Counted;
    BOOLEAN Online;
} KR_NODE;

WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(KR_NODE, KrNode)
WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(KR_CLIENT, KrClient)

static struct {
    KSPIN_LOCK Lock;
    KR_GATE Gate;
    WDFDEVICE Controller;
    WDFWAITLOCK Lifetime;
} State;

DRIVER_INITIALIZE DriverEntry;
EVT_WDF_DRIVER_DEVICE_ADD KrAdd;
EVT_WDF_OBJECT_CONTEXT_CLEANUP KrRemoved;
EVT_WDF_DEVICE_D0_EXIT KrPowerDown;
EVT_WDF_IO_QUEUE_IO_INTERNAL_DEVICE_CONTROL KrInternal;
EVT_WDF_REQUEST_COMPLETION_ROUTINE KrConnected;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL KrCommand;
EVT_WDF_FILE_CLEANUP KrCleanup;
EVT_WDF_DEVICE_FILE_CREATE KrCreateFile;

// The callback only uses the length of a batch. No per-key lookup, buffer,
// injection, mouse callback, input log, or path for reading input from the app.
static VOID KrKeyboard(PDEVICE_OBJECT filter, PKEYBOARD_INPUT_DATA start,
                       PKEYBOARD_INPUT_DATA end, PULONG consumed)
{
    KR_NODE *node = KrNode(WdfWdmDeviceGetWdfDeviceHandle(filter));
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    int block = KrBlocking(&State.Gate, KeQueryInterruptTime());
    KeReleaseSpinLock(&State.Lock, irql);
    KrBatch(block, (ULONG)(end - start), (KR_DELIVER)node->Upper.ClassService,
            node->Upper.ClassDeviceObject, start, end, consumed);
}

// Keep the original callback intact while a lower driver is using it.
static VOID KrFinishConnect(WDFREQUEST request, WDFDEVICE device, NTSTATUS status)
{
    KR_NODE *node = KrNode(device);
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    if (NT_SUCCESS(status)) {
        if (!node->Online && node->Counted) {
            node->Online = TRUE;
            ++State.Gate.Connected;
        }
    } else {
        node->Upper.ClassService = NULL;
        node->Upper.ClassDeviceObject = NULL;
    }
    KeReleaseSpinLock(&State.Lock, irql);
    WdfRequestComplete(request, status);
}

_Use_decl_annotations_
VOID KrConnected(WDFREQUEST request, WDFIOTARGET target,
                 PWDF_REQUEST_COMPLETION_PARAMS params, WDFCONTEXT context)
{
    UNREFERENCED_PARAMETER(target);
    KrFinishConnect(request, (WDFDEVICE)context, params->IoStatus.Status);
}

_Use_decl_annotations_
VOID KrInternal(WDFQUEUE queue, WDFREQUEST request, size_t output, size_t input, ULONG code)
{
    WDFDEVICE device = WdfIoQueueGetDevice(queue);
    WDFIOTARGET target = WdfDeviceGetIoTarget(device);
    UNREFERENCED_PARAMETER(output);
    UNREFERENCED_PARAMETER(input);
    if (code != IOCTL_INTERNAL_KEYBOARD_CONNECT) {
        WDF_REQUEST_SEND_OPTIONS opt;
        WDF_REQUEST_SEND_OPTIONS_INIT(&opt, WDF_REQUEST_SEND_OPTION_SEND_AND_FORGET);
        if (!WdfRequestSend(request, target, &opt))
            WdfRequestComplete(request, WdfRequestGetStatus(request));
        return;
    }
    CONNECT_DATA *data = NULL;
    NTSTATUS result = WdfRequestRetrieveInputBuffer(request, sizeof(*data), (PVOID *)&data, NULL);
    if (!NT_SUCCESS(result) || !data->ClassService || !data->ClassDeviceObject) {
        WdfRequestComplete(request, NT_SUCCESS(result) ? STATUS_INVALID_PARAMETER : result);
        return;
    }
    KR_NODE *node = KrNode(device);
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    if (node->Upper.ClassService) {
        KeReleaseSpinLock(&State.Lock, irql);
        WdfRequestComplete(request, STATUS_SHARING_VIOLATION);
        return;
    }
    node->Upper = *data;
    data->ClassDeviceObject = WdfDeviceWdmGetDeviceObject(device);
    data->ClassService = (PVOID)KrKeyboard;
    KeReleaseSpinLock(&State.Lock, irql);
    WdfRequestFormatRequestUsingCurrentType(request);
    WdfRequestSetCompletionRoutine(request, KrConnected, device);
    if (!WdfRequestSend(request, target, WDF_NO_SEND_OPTIONS))
        KrFinishConnect(request, device, WdfRequestGetStatus(request));
}

_Use_decl_annotations_
VOID KrCreateFile(WDFDEVICE device, WDFREQUEST request, WDFFILEOBJECT file)
{
    UNREFERENCED_PARAMETER(device);
    PCUNICODE_STRING name = WdfFileObjectGetFileName(file);
    ULONG session = 0;
    if ((name && name->Length) || WdfRequestGetRequestorMode(request) != UserMode ||
        !NT_SUCCESS(IoGetRequestorSessionId(WdfRequestWdmGetIrp(request), &session)) || !session) {
        WdfRequestComplete(request, STATUS_ACCESS_DENIED);
        return;
    }
    KrClient(file)->Closing = 0;
    WdfRequestComplete(request, STATUS_SUCCESS);
}

_Use_decl_annotations_
VOID KrCleanup(WDFFILEOBJECT file)
{
    KIRQL irql;
    KR_CLIENT *client = KrClient(file);
    KeAcquireSpinLock(&State.Lock, &irql);
    KrClose(&State.Gate, client);
    KeReleaseSpinLock(&State.Lock, irql);
}

_Use_decl_annotations_
VOID KrCommand(WDFQUEUE queue, WDFREQUEST request, size_t output, size_t input, ULONG code)
{
    WDFFILEOBJECT file = WdfRequestGetFileObject(request);
    if (!file || input != 0 || output != sizeof(ULONG) ||
        (code != KR_ARM && code != KR_RENEW && code != KR_RELEASE && code != KR_VERSION)) {
        WdfRequestComplete(request, STATUS_INVALID_DEVICE_REQUEST);
        return;
    }
    ULONG *reply = NULL;
    NTSTATUS status = WdfRequestRetrieveOutputBuffer(request, sizeof(*reply), (PVOID *)&reply, NULL);
    if (!NT_SUCCESS(status)) {
        WdfRequestComplete(request, status);
        return;
    }
    KR_CLIENT *client = KrClient(file);
    WDFDEVICE device = WdfIoQueueGetDevice(queue);
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    if (device != State.Controller || client->Closing) {
        status = STATUS_DEVICE_NOT_CONNECTED;
    } else if (!KrDispatch(&State.Gate, client, code, KeQueryInterruptTime())) {
        status = code == KR_RENEW ? STATUS_IO_TIMEOUT : STATUS_DEVICE_NOT_READY;
    }
    KeReleaseSpinLock(&State.Lock, irql);
    *reply = KR_PROTOCOL;
    WdfRequestCompleteWithInformation(request, status, NT_SUCCESS(status) ? sizeof(*reply) : 0);
}

// One exclusive, admin-only handle for the interactive development client.
// A device link only exists while there are PnP filter instances.
static WDFDEVICE KrCreateController(WDFDRIVER driver)
{
    DECLARE_CONST_UNICODE_STRING(name, L"\\Device\\KeyRestKeyboard");
    DECLARE_CONST_UNICODE_STRING(link, L"\\DosDevices\\Global\\KeyRestKeyboard");
    PWDFDEVICE_INIT init = WdfControlDeviceInitAllocate(driver, &SDDL_DEVOBJ_SYS_ALL_ADM_ALL);
    if (!init)
        return NULL;
    WdfDeviceInitSetDeviceType(init, KR_DEVICE_TYPE);
    WdfDeviceInitSetCharacteristics(init, FILE_DEVICE_SECURE_OPEN, TRUE);
    WdfDeviceInitSetExclusive(init, TRUE);
    WDF_FILEOBJECT_CONFIG files;
    WDF_OBJECT_ATTRIBUTES attr;
    WDF_FILEOBJECT_CONFIG_INIT(&files, KrCreateFile, WDF_NO_EVENT_CALLBACK, KrCleanup);
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attr, KR_CLIENT);
    WdfDeviceInitSetFileObjectConfig(init, &files, &attr);
    WDFDEVICE device = NULL;
    NTSTATUS status = WdfDeviceInitAssignName(init, &name);
    if (NT_SUCCESS(status))
        status = WdfDeviceCreate(&init, WDF_NO_OBJECT_ATTRIBUTES, &device);
    if (init)
        WdfDeviceInitFree(init);
    if (!NT_SUCCESS(status))
        return NULL;
    WDF_IO_QUEUE_CONFIG config;
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&config, WdfIoQueueDispatchSequential);
    config.PowerManaged = WdfFalse;
    config.EvtIoDeviceControl = KrCommand;
    status = WdfIoQueueCreate(device, &config, WDF_NO_OBJECT_ATTRIBUTES, NULL);
    if (NT_SUCCESS(status))
        status = WdfDeviceCreateSymbolicLink(device, &link);
    if (!NT_SUCCESS(status)) {
        WdfObjectDelete(device);
        return NULL;
    }
    return device;
}

_Use_decl_annotations_
NTSTATUS KrPowerDown(WDFDEVICE device, WDF_POWER_DEVICE_STATE target)
{
    UNREFERENCED_PARAMETER(target);
    // USB selective suspend is not a system sleep.
    if (WdfDeviceGetSystemPowerAction(device) != PowerActionNone) {
        KIRQL irql;
        KeAcquireSpinLock(&State.Lock, &irql);
        KrOpenGate(&State.Gate);
        KeReleaseSpinLock(&State.Lock, irql);
    }
    return STATUS_SUCCESS;
}

_Use_decl_annotations_
VOID KrRemoved(WDFOBJECT object)
{
    KR_NODE *node = KrNode(object);
    WDFDEVICE retire = NULL;
    if (!node->Counted)
        return;
    WdfWaitLockAcquire(State.Lifetime, NULL);
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    KrDetach(&State.Gate, node->Online);
    node->Counted = FALSE;
    if (!State.Gate.Attached) {
        retire = State.Controller;
        State.Controller = NULL;
    }
    KeReleaseSpinLock(&State.Lock, irql);
    if (retire)
        WdfObjectDelete(retire);
    WdfWaitLockRelease(State.Lifetime);
}

_Use_decl_annotations_
NTSTATUS KrAdd(WDFDRIVER driver, PWDFDEVICE_INIT init)
{
    WdfFdoInitSetFilter(init);
    WDF_PNPPOWER_EVENT_CALLBACKS power;
    WDF_PNPPOWER_EVENT_CALLBACKS_INIT(&power);
    power.EvtDeviceD0Exit = KrPowerDown;
    WdfDeviceInitSetPnpPowerEventCallbacks(init, &power);
    WDF_OBJECT_ATTRIBUTES attr;
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attr, KR_NODE);
    attr.EvtCleanupCallback = KrRemoved;
    WDFDEVICE device;
    NTSTATUS status = WdfDeviceCreate(&init, &attr, &device);
    if (!NT_SUCCESS(status))
        return status;
    WDF_IO_QUEUE_CONFIG config;
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&config, WdfIoQueueDispatchParallel);
    config.EvtIoInternalDeviceControl = KrInternal;
    status = WdfIoQueueCreate(device, &config, WDF_NO_OBJECT_ATTRIBUTES, NULL);
    if (!NT_SUCCESS(status))
        return status;

    WdfWaitLockAcquire(State.Lifetime, NULL);
    WDFDEVICE next = !State.Controller ? KrCreateController(driver) : NULL;
    KR_NODE *node = KrNode(device);
    KIRQL irql;
    KeAcquireSpinLock(&State.Lock, &irql);
    ++State.Gate.Attached;
    node->Counted = TRUE;
    if (next)
        State.Controller = next;
    KeReleaseSpinLock(&State.Lock, irql);
    if (next)
        WdfControlFinishInitializing(next);
    WdfWaitLockRelease(State.Lifetime);
    // A missing controller leaves all keyboard reports flowing.
    return STATUS_SUCCESS;
}

_Use_decl_annotations_
NTSTATUS DriverEntry(PDRIVER_OBJECT object, PUNICODE_STRING path)
{
    KeInitializeSpinLock(&State.Lock);
    WDF_DRIVER_CONFIG config;
    WDF_DRIVER_CONFIG_INIT(&config, KrAdd);
    WDFDRIVER driver;
    NTSTATUS status = WdfDriverCreate(object, path, WDF_NO_OBJECT_ATTRIBUTES, &config, &driver);
    if (!NT_SUCCESS(status))
        return status;
    WDF_OBJECT_ATTRIBUTES attr;
    WDF_OBJECT_ATTRIBUTES_INIT(&attr);
    attr.ParentObject = driver;
    return WdfWaitLockCreate(&attr, &State.Lifetime);
}
