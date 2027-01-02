/*
 * AF.MIXER – CLAP-Testplugin (nur für die automatischen Tests des Plugin-Hosts).
 * Zwei Plugins: "af.test.gain" (Effekt, Parameter Gain 0..2 und Crash-Schalter) und
 * "af.test.synth" (Instrument, Sinus je Note, Parameter Level). Zustand: Gain bzw. Level als double.
 * GPL-3.0-or-later; nutzt die CLAP-Header (MIT).
 */
#include <clap/clap.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef struct {
   clap_plugin_t plugin;
   const clap_host_t *host;
   int is_synth;
   double gain;      /* Effekt: Gain, Synth: Level */
   double crash;
   double sample_rate;
   double phase[128];
   int active[128];
   float velocity[128];
   double tuning[128];   /* Halbtöne, aus Note Expression */
   double bend;          /* Halbtöne, aus einer MIDI-2.0-Nachricht */
} test_plugin_t;

static const char *gain_features[] = {CLAP_PLUGIN_FEATURE_AUDIO_EFFECT, CLAP_PLUGIN_FEATURE_UTILITY, NULL};
static const char *synth_features[] = {CLAP_PLUGIN_FEATURE_INSTRUMENT, CLAP_PLUGIN_FEATURE_SYNTHESIZER, NULL};

static const clap_plugin_descriptor_t gain_desc = {CLAP_VERSION_INIT, "af.test.gain", "AF Test Gain", "AF.MIXER", "", "", "", "1.0.0", "Test gain", gain_features};
static const clap_plugin_descriptor_t synth_desc = {CLAP_VERSION_INIT, "af.test.synth", "AF Test Synth", "AF.MIXER", "", "", "", "1.0.0", "Test synth", synth_features};

#ifdef AF_TEST_SHELL
/* Sammeldatei wie eine WaveShell: 40 Plugins, Nr. 7 stürzt beim Laden ab, Nr. 11 antwortet nie. */
#include <unistd.h>
#define SHELL_COUNT 40
static clap_plugin_descriptor_t shell_desc[SHELL_COUNT];
static char shell_id[SHELL_COUNT][32];
static bool tp_init(const clap_plugin_t *p) {
   if (p->desc == &shell_desc[7]) { volatile int *bad = NULL; *bad = 42; }
   if (p->desc == &shell_desc[11]) for (;;) sleep(1);
   return true;
}
#else
static bool tp_init(const clap_plugin_t *p) { (void)p; return true; }
#endif
static void tp_destroy(const clap_plugin_t *p) { free(p->plugin_data); }
static bool tp_activate(const clap_plugin_t *p, double sr, uint32_t minf, uint32_t maxf) { (void)minf; (void)maxf; ((test_plugin_t *)p->plugin_data)->sample_rate = sr; return true; }
static void tp_deactivate(const clap_plugin_t *p) { (void)p; }
static bool tp_start(const clap_plugin_t *p) { (void)p; return true; }
static void tp_stop(const clap_plugin_t *p) { (void)p; }
static void tp_reset(const clap_plugin_t *p) { (void)p; }

static void handle_event(test_plugin_t *tp, const clap_event_header_t *h) {
   if (h->space_id != CLAP_CORE_EVENT_SPACE_ID) return;
   if (h->type == CLAP_EVENT_PARAM_VALUE) {
      const clap_event_param_value_t *pv = (const clap_event_param_value_t *)h;
      if (pv->param_id == 0) tp->gain = pv->value;
      if (pv->param_id == 1) tp->crash = pv->value;
   } else if (h->type == CLAP_EVENT_NOTE_ON) {
      const clap_event_note_t *n = (const clap_event_note_t *)h;
      if (n->key >= 0 && n->key < 128) { tp->active[n->key] = 1; tp->velocity[n->key] = (float)n->velocity; tp->phase[n->key] = 0; tp->tuning[n->key] = 0; }
   } else if (h->type == CLAP_EVENT_NOTE_EXPRESSION) {
      const clap_event_note_expression_t *e = (const clap_event_note_expression_t *)h;
      if (e->expression_id == CLAP_NOTE_EXPRESSION_TUNING && e->key >= 0 && e->key < 128 && tp->active[e->key]) tp->tuning[e->key] = e->value;
   } else if (h->type == CLAP_EVENT_MIDI2) {
      const clap_event_midi2_t *m = (const clap_event_midi2_t *)h;
      if ((m->data[0] & 0xF0F00000u) == 0x40E00000u) tp->bend = ((double)m->data[1] - 2147483648.0) / 2147483648.0 * 2.0;
   } else if (h->type == CLAP_EVENT_NOTE_OFF) {
      const clap_event_note_t *n = (const clap_event_note_t *)h;
      if (n->key >= 0 && n->key < 128) tp->active[n->key] = 0;
      if (n->key < 0) memset(tp->active, 0, sizeof(tp->active));
   }
}

static clap_process_status tp_process(const clap_plugin_t *p, const clap_process_t *proc) {
   test_plugin_t *tp = (test_plugin_t *)p->plugin_data;
   uint32_t n = proc->in_events->size(proc->in_events);
   for (uint32_t i = 0; i < n; ++i) handle_event(tp, proc->in_events->get(proc->in_events, i));
   if (tp->crash > 0.5) { volatile int *bad = NULL; *bad = 42; }
   float **out = proc->audio_outputs[0].data32;
   for (uint32_t f = 0; f < proc->frames_count; ++f) {
      double l = 0, r = 0;
      if (tp->is_synth) {
         for (int k = 0; k < 128; ++k) if (tp->active[k]) {
            double freq = 440.0 * pow(2.0, (k - 69 + tp->tuning[k] + tp->bend) / 12.0);
            double s = sin(tp->phase[k]) * tp->velocity[k] * 0.2 * tp->gain;
            tp->phase[k] += 2 * M_PI * freq / tp->sample_rate;
            l += s; r += s;
         }
      } else {
         l = proc->audio_inputs[0].data32[0][f] * tp->gain;
         r = proc->audio_inputs[0].data32[1][f] * tp->gain;
      }
      out[0][f] = (float)l; out[1][f] = (float)r;
   }
   return CLAP_PROCESS_CONTINUE;
}

/* note ports */
static uint32_t np_count(const clap_plugin_t *p, bool is_input) { (void)p; return is_input ? 1 : 0; }
static bool np_get(const clap_plugin_t *p, uint32_t index, bool is_input, clap_note_port_info_t *info) {
   (void)p;
   if (index != 0 || !is_input) return false;
   memset(info, 0, sizeof(*info));
   info->supported_dialects = CLAP_NOTE_DIALECT_CLAP | CLAP_NOTE_DIALECT_MIDI2;
   info->preferred_dialect = CLAP_NOTE_DIALECT_CLAP;
   return true;
}
static const clap_plugin_note_ports_t note_ports_ext = {np_count, np_get};

/* params */
static uint32_t pr_count(const clap_plugin_t *p) { return ((test_plugin_t *)p->plugin_data)->is_synth ? 1 : 2; }
static bool pr_info(const clap_plugin_t *p, uint32_t index, clap_param_info_t *info) {
   test_plugin_t *tp = (test_plugin_t *)p->plugin_data;
   memset(info, 0, sizeof(*info));
   info->id = index;
   info->flags = CLAP_PARAM_IS_AUTOMATABLE;
   if (index == 0) { strcpy(info->name, tp->is_synth ? "Level" : "Gain"); info->min_value = 0; info->max_value = 2; info->default_value = 1; return true; }
   if (index == 1 && !tp->is_synth) { strcpy(info->name, "Crash"); info->flags |= CLAP_PARAM_IS_STEPPED; info->min_value = 0; info->max_value = 1; info->default_value = 0; return true; }
   return false;
}
static bool pr_value(const clap_plugin_t *p, clap_id id, double *v) { test_plugin_t *tp = (test_plugin_t *)p->plugin_data; *v = id == 0 ? tp->gain : tp->crash; return true; }
static bool pr_to_text(const clap_plugin_t *p, clap_id id, double v, char *out, uint32_t cap) { (void)p; snprintf(out, cap, id == 0 ? "%.2fx" : "%.0f", v); return true; }
static bool pr_from_text(const clap_plugin_t *p, clap_id id, const char *t, double *v) { (void)p; (void)id; *v = atof(t); return true; }
static void pr_flush(const clap_plugin_t *p, const clap_input_events_t *in, const clap_output_events_t *out) {
   (void)out; test_plugin_t *tp = (test_plugin_t *)p->plugin_data;
   uint32_t n = in->size(in); for (uint32_t i = 0; i < n; ++i) handle_event(tp, in->get(in, i));
}
static const clap_plugin_params_t params_ext = {pr_count, pr_info, pr_value, pr_to_text, pr_from_text, pr_flush};

/* state */
static bool st_save(const clap_plugin_t *p, const clap_ostream_t *s) { double g = ((test_plugin_t *)p->plugin_data)->gain; return s->write(s, &g, sizeof g) == sizeof g; }
static bool st_load(const clap_plugin_t *p, const clap_istream_t *s) { double g; if (s->read(s, &g, sizeof g) != sizeof g) return false; ((test_plugin_t *)p->plugin_data)->gain = g; return true; }
static const clap_plugin_state_t state_ext = {st_save, st_load};

/* audio ports */
static uint32_t ap_count(const clap_plugin_t *p, bool is_input) { return is_input && ((test_plugin_t *)p->plugin_data)->is_synth ? 0 : 1; }
static bool ap_get(const clap_plugin_t *p, uint32_t index, bool is_input, clap_audio_port_info_t *info) {
   (void)p; (void)index; memset(info, 0, sizeof(*info)); info->id = is_input ? 0 : 1; strcpy(info->name, "Main");
   info->flags = CLAP_AUDIO_PORT_IS_MAIN; info->channel_count = 2; info->port_type = CLAP_PORT_STEREO; info->in_place_pair = CLAP_INVALID_ID; return true;
}
static const clap_plugin_audio_ports_t ports_ext = {ap_count, ap_get};

/* latency: Effekt meldet 64 Samples (Test des Latenzausgleichs) */
static uint32_t lat_get(const clap_plugin_t *p) { return ((test_plugin_t *)p->plugin_data)->is_synth ? 0 : 64; }
static const clap_plugin_latency_t latency_ext = {lat_get};

static const void *tp_ext(const clap_plugin_t *p, const char *id) {
   (void)p;
   if (!strcmp(id, CLAP_EXT_PARAMS)) return &params_ext;
   if (!strcmp(id, CLAP_EXT_NOTE_PORTS) && ((test_plugin_t *)p->plugin_data)->is_synth) return &note_ports_ext;
   if (!strcmp(id, CLAP_EXT_STATE)) return &state_ext;
   if (!strcmp(id, CLAP_EXT_AUDIO_PORTS)) return &ports_ext;
   if (!strcmp(id, CLAP_EXT_LATENCY)) return &latency_ext;
   return NULL;
}
static void tp_main(const clap_plugin_t *p) { (void)p; }

static const clap_plugin_t *create(const clap_host_t *host, int synth) {
   test_plugin_t *tp = calloc(1, sizeof(test_plugin_t));
   tp->host = host; tp->is_synth = synth; tp->gain = 1.0; tp->sample_rate = 48000;
   tp->plugin.desc = synth ? &synth_desc : &gain_desc;
   tp->plugin.plugin_data = tp;
   tp->plugin.init = tp_init; tp->plugin.destroy = tp_destroy; tp->plugin.activate = tp_activate; tp->plugin.deactivate = tp_deactivate;
   tp->plugin.start_processing = tp_start; tp->plugin.stop_processing = tp_stop; tp->plugin.reset = tp_reset; tp->plugin.process = tp_process;
   tp->plugin.get_extension = tp_ext; tp->plugin.on_main_thread = tp_main;
   /* Der Host muss seine Erweiterungen liefern können. */
   host->get_extension(host, CLAP_EXT_LOG);
   return &tp->plugin;
}

#ifdef AF_TEST_SHELL
static uint32_t f_count(const clap_plugin_factory_t *f) { (void)f; return SHELL_COUNT; }
static const clap_plugin_descriptor_t *f_desc(const clap_plugin_factory_t *f, uint32_t i) {
   (void)f; if (i >= SHELL_COUNT) return NULL;
   snprintf(shell_id[i], sizeof shell_id[i], "af.test.shell.%u", i);
   clap_plugin_descriptor_t desc = {CLAP_VERSION_INIT, shell_id[i], shell_id[i], "AF.MIXER", "", "", "", "1.0.0", "Shell", gain_features};
   memcpy(&shell_desc[i], &desc, sizeof desc);
   return &shell_desc[i];
}
static const clap_plugin_t *f_create(const clap_plugin_factory_t *f, const clap_host_t *host, const char *id) {
   (void)f;
   for (uint32_t i = 0; i < SHELL_COUNT; ++i) if (!strcmp(id, shell_id[i])) {
      const clap_plugin_t *p = create(host, 0);
      ((test_plugin_t *)p->plugin_data)->plugin.desc = &shell_desc[i];
      return p;
   }
   return NULL;
}
#else
static uint32_t f_count(const clap_plugin_factory_t *f) { (void)f; return 2; }
static const clap_plugin_descriptor_t *f_desc(const clap_plugin_factory_t *f, uint32_t i) { (void)f; return i == 0 ? &gain_desc : i == 1 ? &synth_desc : NULL; }
static const clap_plugin_t *f_create(const clap_plugin_factory_t *f, const clap_host_t *host, const char *id) {
   (void)f; if (!clap_version_is_compatible(host->clap_version)) return NULL;
   if (!strcmp(id, gain_desc.id)) return create(host, 0);
   if (!strcmp(id, synth_desc.id)) return create(host, 1);
   return NULL;
}
#endif
static const clap_plugin_factory_t factory = {f_count, f_desc, f_create};

static bool e_init(const char *path) { (void)path; return true; }
static void e_deinit(void) {}
static const void *e_factory(const char *id) { return !strcmp(id, CLAP_PLUGIN_FACTORY_ID) ? &factory : NULL; }
CLAP_EXPORT const clap_plugin_entry_t clap_entry = {CLAP_VERSION_INIT, e_init, e_deinit, e_factory};
