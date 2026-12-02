// AF.MIXER – VST3-Testplugin (nur für die automatischen Tests des Plugin-Hosts).
// Getrennter Prozessor (IComponent + IAudioProcessor) und Controller (IEditController), wie bei den meisten
// echten Plugins. Parameter 0 „Gain“ (normalisiert, Klartext 0..2), Parameter 1 „Crash“. Latenz 32 Samples.
// GPL-3.0-or-later; nutzt nur die VST3-Schnittstellen-Header (MIT).
#include "pluginterfaces/base/ipluginbase.h"
#include "pluginterfaces/base/ibstream.h"
#include "pluginterfaces/vst/ivstcomponent.h"
#include "pluginterfaces/vst/ivstaudioprocessor.h"
#include "pluginterfaces/vst/ivsteditcontroller.h"
#include "pluginterfaces/vst/ivstparameterchanges.h"
#include "pluginterfaces/vst/ivsthostapplication.h"
#include <atomic>
#include <cstdio>
#include <cstring>

using namespace Steinberg;
using namespace Steinberg::Vst;

static const TUID ProcessorCid = INLINE_UID (0xAF000001, 0x11112222, 0x33334444, 0x55556666);
static const TUID ControllerCid = INLINE_UID (0xAF000002, 0x11112222, 0x33334444, 0x55556666);

static bool same (const TUID a, const TUID b) { return memcmp (a, b, sizeof (TUID)) == 0; }
static void copy16 (char16* dst, const char* src) { int i = 0; for (; src[i] && i < 127; ++i) dst[i] = (char16)src[i]; dst[i] = 0; }

class Processor : public IComponent, public IAudioProcessor
{
public:
	std::atomic<uint32> refs {1};
	double gain = 0.5; // normalisiert (Klartext 1.0)
	double crash = 0;
	tresult PLUGIN_API queryInterface (const TUID iid, void** obj) override
	{
		if (same (iid, FUnknown_iid) || same (iid, IPluginBase_iid) || same (iid, IComponent_iid)) { *obj = static_cast<IComponent*> (this); addRef (); return kResultOk; }
		if (same (iid, IAudioProcessor_iid)) { *obj = static_cast<IAudioProcessor*> (this); addRef (); return kResultOk; }
		*obj = nullptr; return kNoInterface;
	}
	uint32 PLUGIN_API addRef () override { return ++refs; }
	uint32 PLUGIN_API release () override { uint32 r = --refs; if (r == 0) delete this; return r; }
	tresult PLUGIN_API initialize (FUnknown* context) override
	{
		IHostApplication* app = nullptr;
		if (!context || context->queryInterface (IHostApplication_iid, (void**)&app) != kResultOk || !app) return kResultFalse;
		String128 name; app->getName (name); app->release ();
		return name[0] ? kResultOk : kResultFalse;
	}
	tresult PLUGIN_API terminate () override { return kResultOk; }
	tresult PLUGIN_API getControllerClassId (TUID classId) override { memcpy (classId, ControllerCid, sizeof (TUID)); return kResultOk; }
	tresult PLUGIN_API setIoMode (IoMode) override { return kResultOk; }
	int32 PLUGIN_API getBusCount (MediaType type, BusDirection) override { return type == kAudio ? 1 : 0; }
	tresult PLUGIN_API getBusInfo (MediaType type, BusDirection dir, int32 index, BusInfo& bus) override
	{
		if (type != kAudio || index != 0) return kInvalidArgument;
		bus.mediaType = kAudio; bus.direction = dir; bus.channelCount = 2; copy16 (bus.name, "Main"); bus.busType = kMain; bus.flags = BusInfo::kDefaultActive; return kResultOk;
	}
	tresult PLUGIN_API getRoutingInfo (RoutingInfo&, RoutingInfo&) override { return kNotImplemented; }
	tresult PLUGIN_API activateBus (MediaType, BusDirection, int32, TBool) override { return kResultOk; }
	tresult PLUGIN_API setActive (TBool) override { return kResultOk; }
	tresult PLUGIN_API setState (IBStream* s) override { int32 n = 0; double g; if (s->read (&g, sizeof g, &n) != kResultOk || n != sizeof g) return kResultFalse; gain = g; return kResultOk; }
	tresult PLUGIN_API getState (IBStream* s) override { int32 n = 0; return s->write (&gain, sizeof gain, &n); }
	tresult PLUGIN_API setBusArrangements (SpeakerArrangement* ins, int32 nIns, SpeakerArrangement* outs, int32 nOuts) override
	{ return nIns == 1 && nOuts == 1 && ins[0] == SpeakerArr::kStereo && outs[0] == SpeakerArr::kStereo ? kResultTrue : kResultFalse; }
	tresult PLUGIN_API getBusArrangement (BusDirection, int32, SpeakerArrangement& arr) override { arr = SpeakerArr::kStereo; return kResultOk; }
	tresult PLUGIN_API canProcessSampleSize (int32 size) override { return size == kSample32 ? kResultTrue : kResultFalse; }
	uint32 PLUGIN_API getLatencySamples () override { return 32; }
	tresult PLUGIN_API setupProcessing (ProcessSetup&) override { return kResultOk; }
	tresult PLUGIN_API setProcessing (TBool) override { return kResultOk; }
	tresult PLUGIN_API process (ProcessData& data) override
	{
		if (data.inputParameterChanges)
			for (int32 i = 0; i < data.inputParameterChanges->getParameterCount (); ++i)
			{
				IParamValueQueue* q = data.inputParameterChanges->getParameterData (i);
				int32 offset; ParamValue v;
				if (q && q->getPointCount () > 0 && q->getPoint (q->getPointCount () - 1, offset, v) == kResultOk)
				{ if (q->getParameterId () == 0) gain = v; else if (q->getParameterId () == 1) crash = v; }
			}
		if (crash > 0.5) { volatile int* bad = nullptr; *bad = 1; }
		if (data.numInputs < 1 || data.numOutputs < 1) return kResultOk;
		for (int c = 0; c < 2; ++c)
			for (int32 f = 0; f < data.numSamples; ++f)
				data.outputs[0].channelBuffers32[c][f] = data.inputs[0].channelBuffers32[c][f] * (float)(gain * 2.0);
		return kResultOk;
	}
	uint32 PLUGIN_API getTailSamples () override { return 0; }
};

class Controller : public IEditController
{
public:
	std::atomic<uint32> refs {1};
	double values[2] = {0.5, 0};
	IComponentHandler* handler = nullptr;
	tresult PLUGIN_API queryInterface (const TUID iid, void** obj) override
	{
		if (same (iid, FUnknown_iid) || same (iid, IPluginBase_iid) || same (iid, IEditController_iid)) { *obj = this; addRef (); return kResultOk; }
		*obj = nullptr; return kNoInterface;
	}
	uint32 PLUGIN_API addRef () override { return ++refs; }
	uint32 PLUGIN_API release () override { uint32 r = --refs; if (r == 0) delete this; return r; }
	tresult PLUGIN_API initialize (FUnknown*) override { return kResultOk; }
	tresult PLUGIN_API terminate () override { if (handler) handler->release (); handler = nullptr; return kResultOk; }
	// Wie JUCE: meldet schon hier (während der Host das Plugin aufbaut) geänderte Werte und Parameter-Zuordnung.
	tresult PLUGIN_API setComponentState (IBStream* s) override
	{
		int32 n = 0; double g;
		if (s->read (&g, sizeof g, &n) == kResultOk && n == sizeof g) values[0] = g;
		if (handler) handler->restartComponent (kParamValuesChanged | kParamIDMappingChanged);
		return kResultOk;
	}
	tresult PLUGIN_API setState (IBStream*) override { return kResultOk; }
	tresult PLUGIN_API getState (IBStream*) override { return kResultOk; }
	int32 PLUGIN_API getParameterCount () override { return 2; }
	tresult PLUGIN_API getParameterInfo (int32 index, ParameterInfo& info) override
	{
		if (index < 0 || index > 1) return kInvalidArgument;
		memset (&info, 0, sizeof info);
		info.id = (ParamID)index;
		copy16 (info.title, index == 0 ? "Gain" : "Crash");
		copy16 (info.shortTitle, index == 0 ? "Gain" : "Crash");
		copy16 (info.units, index == 0 ? "x" : "");
		info.stepCount = index == 0 ? 0 : 1;
		info.defaultNormalizedValue = index == 0 ? 0.5 : 0.0;
		info.flags = ParameterInfo::kCanAutomate;
		return kResultOk;
	}
	tresult PLUGIN_API getParamStringByValue (ParamID id, ParamValue v, String128 out) override
	{ char text[64]; snprintf (text, sizeof text, id == 0 ? "%.2fx" : "%.0f", id == 0 ? v * 2 : v); copy16 (out, text); return kResultOk; }
	tresult PLUGIN_API getParamValueByString (ParamID, TChar*, ParamValue&) override { return kNotImplemented; }
	ParamValue PLUGIN_API normalizedParamToPlain (ParamID id, ParamValue v) override { return id == 0 ? v * 2 : v; }
	ParamValue PLUGIN_API plainParamToNormalized (ParamID id, ParamValue v) override { return id == 0 ? v / 2 : v; }
	ParamValue PLUGIN_API getParamNormalized (ParamID id) override { return id < 2 ? values[id] : 0; }
	tresult PLUGIN_API setParamNormalized (ParamID id, ParamValue v) override { if (id < 2) values[id] = v; return kResultOk; }
	tresult PLUGIN_API setComponentHandler (IComponentHandler* h) override { if (h) h->addRef (); if (handler) handler->release (); handler = h; return kResultOk; }
	IPlugView* PLUGIN_API createView (FIDString) override { return nullptr; }
};

class Factory : public IPluginFactory2
{
public:
	tresult PLUGIN_API queryInterface (const TUID iid, void** obj) override
	{
		if (same (iid, FUnknown_iid) || same (iid, IPluginFactory_iid) || same (iid, IPluginFactory2_iid)) { *obj = this; return kResultOk; }
		*obj = nullptr; return kNoInterface;
	}
	uint32 PLUGIN_API addRef () override { return 1; }
	uint32 PLUGIN_API release () override { return 1; }
	tresult PLUGIN_API getFactoryInfo (PFactoryInfo* info) override { memset (info, 0, sizeof *info); strcpy (info->vendor, "AF.MIXER"); return kResultOk; }
	int32 PLUGIN_API countClasses () override { return 2; }
	tresult PLUGIN_API getClassInfo (int32 index, PClassInfo* info) override
	{
		if (index < 0 || index > 1) return kInvalidArgument;
		memset (info, 0, sizeof *info);
		memcpy (info->cid, index == 0 ? ProcessorCid : ControllerCid, sizeof (TUID));
		info->cardinality = PClassInfo::kManyInstances;
		strcpy (info->category, index == 0 ? kVstAudioEffectClass : kVstComponentControllerClass);
		strcpy (info->name, "AF Test VST3 Gain");
		return kResultOk;
	}
	tresult PLUGIN_API getClassInfo2 (int32 index, PClassInfo2* info) override
	{
		if (index < 0 || index > 1) return kInvalidArgument;
		memset (info, 0, sizeof *info);
		memcpy (info->cid, index == 0 ? ProcessorCid : ControllerCid, sizeof (TUID));
		info->cardinality = PClassInfo::kManyInstances;
		strcpy (info->category, index == 0 ? kVstAudioEffectClass : kVstComponentControllerClass);
		strcpy (info->name, "AF Test VST3 Gain");
		strcpy (info->subCategories, index == 0 ? "Fx|Tools" : "");
		strcpy (info->vendor, "AF.MIXER");
		strcpy (info->version, "1.0.0");
		strcpy (info->sdkVersion, "VST 3.8");
		return kResultOk;
	}
	tresult PLUGIN_API createInstance (FIDString cid, FIDString iid, void** obj) override
	{
		*obj = nullptr;
		if (same (cid, ProcessorCid)) { auto* p = new Processor; tresult r = p->queryInterface (iid, obj); p->release (); return r; }
		if (same (cid, ControllerCid)) { auto* c = new Controller; tresult r = c->queryInterface (iid, obj); c->release (); return r; }
		return kNoInterface;
	}
};

static Factory factory;
extern "C" {
SMTG_EXPORT_SYMBOL IPluginFactory* PLUGIN_API GetPluginFactory () { return &factory; }
SMTG_EXPORT_SYMBOL bool ModuleEntry (void*) { return true; }
SMTG_EXPORT_SYMBOL bool ModuleExit () { return true; }
}
