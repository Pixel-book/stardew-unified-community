window.launchRender=(function(){
const _Vue = Vue
const { createVNode: _createVNode, createElementVNode: _createElementVNode, createCommentVNode: _createCommentVNode, createTextVNode: _createTextVNode } = _Vue

const _hoisted_1 = ["data-theme"]
const _hoisted_2 = {
  ref: "landscape",
  class: "landscape",
  "aria-hidden": "true"
}
const _hoisted_3 = ["inert"]
const _hoisted_4 = ["aria-label", "onClick"]
const _hoisted_5 = { class: "actions" }
const _hoisted_6 = ["aria-label", "title", "aria-pressed", "data-playback", "disabled", "onClick"]
const _hoisted_7 = ["aria-label", "title", "onClick"]
const _hoisted_8 = ["aria-label", "title", "onClick"]
const _hoisted_9 = ["aria-label", "title", "onClick"]
const _hoisted_10 = ["inert"]
const _hoisted_11 = {
  ref: "wordmark",
  class: "brand",
  role: "img",
  "aria-label": "Stardew Unified",
  width: "208",
  height: "72"
}
const _hoisted_12 = { class: "menu" }
const _hoisted_13 = {
  key: 0,
  class: "start"
}
const _hoisted_14 = ["onClick", "title"]
const _hoisted_15 = { class: "selection" }
const _hoisted_16 = ["onClick", "disabled", "aria-label"]
const _hoisted_17 = { class: "action-label" }
const _hoisted_18 = { class: "shortcuts" }
const _hoisted_19 = ["aria-label", "onClick"]
const _hoisted_20 = { class: "action-label" }
const _hoisted_21 = ["aria-label", "title", "onClick"]
const _hoisted_22 = { class: "action-label" }
const _hoisted_23 = ["aria-label", "title", "onClick"]
const _hoisted_24 = { class: "action-label" }
const _hoisted_25 = ["onClick"]
const _hoisted_26 = ["data-page", "inert", "aria-label"]
const _hoisted_27 = { class: "bar" }
const _hoisted_28 = ["aria-label", "onClick", "disabled"]
const _hoisted_29 = {
  class: "body",
  ref: "sheet"
}
const _hoisted_30 = { class: "between" }
const _hoisted_31 = ["onClick"]
const _hoisted_32 = ["onSubmit"]
const _hoisted_33 = ["onUpdate:modelValue", "placeholder", "aria-label"]
const _hoisted_34 = ["disabled", "onClick"]
const _hoisted_35 = ["disabled"]
const _hoisted_36 = ["onClick"]
const _hoisted_37 = { class: "note" }
const _hoisted_38 = { class: "theme-grid" }
const _hoisted_39 = ["aria-pressed", "onClick"]
const _hoisted_40 = { class: "setting" }
const _hoisted_41 = ["onUpdate:modelValue", "onChange"]
const _hoisted_42 = { class: "between" }
const _hoisted_43 = { class: "farm-grid" }
const _hoisted_44 = ["aria-pressed", "onClick"]
const _hoisted_45 = {
  key: 0,
  class: "note"
}
const _hoisted_46 = {
  key: 1,
  class: "note"
}
const _hoisted_47 = {
  key: 2,
  class: "note"
}
const _hoisted_48 = { class: "target" }
const _hoisted_49 = { class: "note" }
const _hoisted_50 = { class: "note" }
const _hoisted_51 = { class: "note" }
const _hoisted_52 = { class: "note warning" }
const _hoisted_53 = { class: "between" }
const _hoisted_54 = ["onClick"]
const _hoisted_55 = ["onClick", "disabled"]
const _hoisted_56 = ["onClick", "disabled"]
const _hoisted_57 = ["onClick", "disabled", "aria-label"]
const _hoisted_58 = {
  key: 0,
  class: "note"
}
const _hoisted_59 = {
  key: 1,
  class: "note"
}
const _hoisted_60 = {
  key: 5,
  class: "host-form"
}
const _hoisted_61 = ["onSubmit"]
const _hoisted_62 = { for: "hostAddress" }
const _hoisted_63 = ["onUpdate:modelValue", "disabled"]
const _hoisted_64 = ["disabled"]
const _hoisted_65 = ["onSubmit"]
const _hoisted_66 = { class: "between" }
const _hoisted_67 = ["onClick", "disabled"]
const _hoisted_68 = { key: 0 }
const _hoisted_69 = { key: 1 }
const _hoisted_70 = { key: 2 }
const _hoisted_71 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_72 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_73 = ["disabled"]
const _hoisted_74 = { class: "between" }
const _hoisted_75 = ["disabled", "onClick"]
const _hoisted_76 = ["onSubmit"]
const _hoisted_77 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_78 = { class: "setting" }
const _hoisted_79 = ["onUpdate:modelValue"]
const _hoisted_80 = ["value"]
const _hoisted_81 = { class: "setting" }
const _hoisted_82 = ["onUpdate:modelValue"]
const _hoisted_83 = ["value"]
const _hoisted_84 = ["disabled"]
const _hoisted_85 = { class: "between" }
const _hoisted_86 = ["onClick", "disabled"]
const _hoisted_87 = ["onClick", "disabled"]
const _hoisted_88 = { key: 0 }
const _hoisted_89 = ["disabled", "onClick"]
const _hoisted_90 = ["disabled", "onClick"]
const _hoisted_91 = { key: 2 }
const _hoisted_92 = {
  key: 2,
  role: "status"
}
const _hoisted_93 = ["onClick"]
const _hoisted_94 = ["onClick"]
const _hoisted_95 = { key: 0 }
const _hoisted_96 = { class: "between" }
const _hoisted_97 = ["onClick", "disabled"]
const _hoisted_98 = {
  key: 1,
  class: "note"
}
const _hoisted_99 = ["onClick"]
const _hoisted_100 = { for: "roomInput" }
const _hoisted_101 = ["onSubmit"]
const _hoisted_102 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_103 = ["disabled"]
const _hoisted_104 = ["onClick"]
const _hoisted_105 = ["onClick"]
const _hoisted_106 = { key: 0 }
const _hoisted_107 = { class: "note" }
const _hoisted_108 = { class: "target" }
const _hoisted_109 = { class: "note" }
const _hoisted_110 = { class: "note" }
const _hoisted_111 = { class: "note" }
const _hoisted_112 = { class: "note warning" }
const _hoisted_113 = { class: "target" }
const _hoisted_114 = { key: 0 }
const _hoisted_115 = ["aria-label"]
const _hoisted_116 = ["onClick"]
const _hoisted_117 = ["onClick"]
const _hoisted_118 = ["onClick"]
const _hoisted_119 = ["onClick"]
const _hoisted_120 = {
  key: 0,
  class: "modquery"
}
const _hoisted_121 = ["onUpdate:modelValue", "onInput", "placeholder", "aria-label", "onKeyup"]
const _hoisted_122 = ["onClick"]
const _hoisted_123 = ["onClick", "disabled"]
const _hoisted_124 = ["onClick", "disabled"]
const _hoisted_125 = { class: "between" }
const _hoisted_126 = ["onClick"]
const _hoisted_127 = ["onClick"]
const _hoisted_128 = { class: "row" }
const _hoisted_129 = {
  key: 0,
  class: "required"
}
const _hoisted_130 = ["value", "onUpdate:modelValue"]
const _hoisted_131 = ["onClick"]
const _hoisted_132 = ["onClick"]
const _hoisted_133 = {
  key: 2,
  class: "translation"
}
const _hoisted_134 = { class: "note" }
const _hoisted_135 = ["aria-label", "disabled", "onUpdate:modelValue", "onInput"]
const _hoisted_136 = ["onClick", "disabled"]
const _hoisted_137 = ["onClick"]
const _hoisted_138 = ["disabled", "onClick"]
const _hoisted_139 = {
  key: 1,
  class: "note"
}
const _hoisted_140 = ["onClick"]
const _hoisted_141 = { class: "note" }
const _hoisted_142 = {
  key: 3,
  class: "line"
}
const _hoisted_143 = ["onClick"]
const _hoisted_144 = ["onClick"]
const _hoisted_145 = {
  key: 4,
  class: "note warning"
}
const _hoisted_146 = ["onClick"]
const _hoisted_147 = {
  key: 0,
  class: "note",
  "aria-live": "polite"
}
const _hoisted_148 = {
  key: 1,
  class: "note"
}
const _hoisted_149 = {
  key: 2,
  class: "catalog-packs"
}
const _hoisted_150 = { class: "catalog-heading" }
const _hoisted_151 = { class: "note" }
const _hoisted_152 = { lang: "en" }
const _hoisted_153 = ["aria-label", "data-catalog-install", "disabled", "onClick"]
const _hoisted_154 = {
  key: 3,
  class: "note"
}
const _hoisted_155 = { class: "shelf" }
const _hoisted_156 = { class: "between" }
const _hoisted_157 = { class: "filepick" }
const _hoisted_158 = ["aria-label", "onChange"]
const _hoisted_159 = {
  key: 0,
  class: "note"
}
const _hoisted_160 = {
  key: 1,
  class: "trust"
}
const _hoisted_161 = ["onUpdate:modelValue"]
const _hoisted_162 = ["onClick"]
const _hoisted_163 = ["open"]
const _hoisted_164 = { class: "note" }
const _hoisted_165 = { lang: "en" }
const _hoisted_166 = { key: 0 }
const _hoisted_167 = ["onClick"]
const _hoisted_168 = { class: "trust" }
const _hoisted_169 = ["onUpdate:modelValue", "onChange"]
const _hoisted_170 = {
  key: 5,
  class: "note"
}
const _hoisted_171 = {
  key: 6,
  class: "note"
}
const _hoisted_172 = {
  key: 7,
  class: "note"
}
const _hoisted_173 = ["onSubmit"]
const _hoisted_174 = ["aria-label"]
const _hoisted_175 = ["disabled"]
const _hoisted_176 = { class: "between" }
const _hoisted_177 = {
  key: 0,
  class: "note"
}
const _hoisted_178 = {
  key: 1,
  class: "note"
}
const _hoisted_179 = ["onClick", "disabled"]
const _hoisted_180 = {
  key: 0,
  class: "shelf remoteFiles"
}
const _hoisted_181 = { class: "note" }
const _hoisted_182 = { class: "note" }
const _hoisted_183 = { class: "note" }
const _hoisted_184 = ["onClick"]
const _hoisted_185 = {
  key: 1,
  class: "note"
}
const _hoisted_186 = { class: "between" }
const _hoisted_187 = ["onClick"]
const _hoisted_188 = { class: "binds" }
const _hoisted_189 = ["onClick", "aria-label"]
const _hoisted_190 = {
  key: 0,
  class: "note"
}
const _hoisted_191 = { class: "keyeditor" }
const _hoisted_192 = ["aria-label", "onUpdate:modelValue"]
const _hoisted_193 = { value: "" }
const _hoisted_194 = ["aria-label", "onUpdate:modelValue"]
const _hoisted_195 = ["value"]
const _hoisted_196 = ["onClick"]
const _hoisted_197 = { class: "note" }
const _hoisted_198 = { class: "note" }
const _hoisted_199 = { class: "note" }
const _hoisted_200 = { class: "note" }
const _hoisted_201 = { class: "note" }
const _hoisted_202 = {
  key: 0,
  class: "note"
}
const _hoisted_203 = ["onUpdate:modelValue"]
const _hoisted_204 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_205 = ["onUpdate:modelValue", "placeholder"]
const _hoisted_206 = ["onClick"]
const _hoisted_207 = {
  key: 2,
  class: "note"
}
const _hoisted_208 = { class: "between" }
const _hoisted_209 = ["onClick", "disabled"]
const _hoisted_210 = {
  key: 0,
  class: "note"
}
const _hoisted_211 = {
  key: 1,
  class: "note"
}
const _hoisted_212 = ["aria-label", "onUpdate:modelValue"]
const _hoisted_213 = ["value"]
const _hoisted_214 = { class: "journal-head" }
const _hoisted_215 = {
  key: 0,
  class: "note"
}
const _hoisted_216 = { class: "badges" }
const _hoisted_217 = {
  key: 3,
  class: "note"
}
const _hoisted_218 = { class: "note" }
const _hoisted_219 = { class: "target" }
const _hoisted_220 = { class: "note" }
const _hoisted_221 = {
  key: 0,
  class: "note",
  role: "alert"
}
const _hoisted_222 = {
  key: 1,
  class: "note",
  role: "alert"
}
const _hoisted_223 = {
  key: 2,
  class: "note",
  role: "alert"
}
const _hoisted_224 = ["aria-label"]
const _hoisted_225 = ["data-light", "aria-pressed", "onClick"]
const _hoisted_226 = {
  key: 3,
  class: "light-dials"
}
const _hoisted_227 = ["onUpdate:modelValue", "aria-label"]
const _hoisted_228 = { class: "row" }
const _hoisted_229 = ["onUpdate:modelValue"]
const _hoisted_230 = {
  key: 4,
  class: "note"
}
const _hoisted_231 = {
  key: 5,
  class: "note"
}
const _hoisted_232 = {
  key: 6,
  class: "note"
}
const _hoisted_233 = {
  key: 7,
  class: "note"
}
const _hoisted_234 = {
  key: 8,
  class: "row"
}
const _hoisted_235 = ["onUpdate:modelValue"]
const _hoisted_236 = {
  key: 9,
  class: "note"
}
const _hoisted_237 = { key: 10 }
const _hoisted_238 = { key: 11 }
const _hoisted_239 = {
  class: "target",
  "aria-live": "polite"
}
const _hoisted_240 = {
  key: 0,
  class: "update-info"
}
const _hoisted_241 = { key: 0 }
const _hoisted_242 = ["aria-valuenow"]
const _hoisted_243 = { key: 2 }
const _hoisted_244 = { key: 3 }
const _hoisted_245 = { key: 4 }
const _hoisted_246 = {
  key: 1,
  class: "note"
}
const _hoisted_247 = {
  key: 2,
  class: "note"
}
const _hoisted_248 = { class: "setting" }
const _hoisted_249 = ["value", "disabled", "onChange"]
const _hoisted_250 = { value: "preview" }
const _hoisted_251 = { value: "stable" }
const _hoisted_252 = ["checked", "disabled", "onChange"]
const _hoisted_253 = { class: "target" }
const _hoisted_254 = ["onClick"]
const _hoisted_255 = { class: "setting" }
const _hoisted_256 = ["value", "aria-label", "onChange"]
const _hoisted_257 = { value: "zh" }
const _hoisted_258 = { value: "ja" }
const _hoisted_259 = { class: "setting launcher-tune" }
const _hoisted_260 = ["aria-label", "value", "onChange", "disabled"]
const _hoisted_261 = { value: "mute" }
const _hoisted_262 = ["value"]
const _hoisted_263 = {
  key: 1,
  class: "note"
}
const _hoisted_264 = ["onClick"]
const _hoisted_265 = ["onClick"]
const _hoisted_266 = ["onClick"]
const _hoisted_267 = { class: "between" }
const _hoisted_268 = ["disabled", "onClick"]
const _hoisted_269 = { class: "note" }
const _hoisted_270 = { class: "audio-grid" }
const _hoisted_271 = ["aria-label", "disabled", "value", "onChange"]
const _hoisted_272 = { value: "" }
const _hoisted_273 = ["value"]
const _hoisted_274 = ["value"]
const _hoisted_275 = { class: "audio-grid" }
const _hoisted_276 = ["aria-label", "disabled", "value", "onChange"]
const _hoisted_277 = { value: "" }
const _hoisted_278 = { value: "1" }
const _hoisted_279 = { value: "0" }
const _hoisted_280 = { class: "setting" }
const _hoisted_281 = ["onUpdate:modelValue", "onChange"]
const _hoisted_282 = { value: "native" }
const _hoisted_283 = { value: "retina" }
const _hoisted_284 = { value: "compatible" }
const _hoisted_285 = { class: "note" }
const _hoisted_286 = ["onClick"]
const _hoisted_287 = { class: "row" }
const _hoisted_288 = ["onUpdate:modelValue", "onChange"]
const _hoisted_289 = ["onClick"]
const _hoisted_290 = { class: "note" }
const _hoisted_291 = { class: "license" }
const _hoisted_292 = {
  key: 0,
  class: "shelf",
  role: "alert"
}
const _hoisted_293 = { class: "note" }
const _hoisted_294 = ["onClick"]
const _hoisted_295 = ["onClick"]
const _hoisted_296 = {
  key: 1,
  class: "bottom create-bottom"
}
const _hoisted_297 = ["onClick", "disabled"]
const _hoisted_298 = ["onClick", "disabled"]
const _hoisted_299 = {
  key: 2,
  class: "bottom"
}
const _hoisted_300 = ["onClick"]
const _hoisted_301 = ["onClick"]
const _hoisted_302 = {
  key: 3,
  class: "bottom"
}
const _hoisted_303 = ["onClick"]
const _hoisted_304 = ["onClick", "disabled"]
const _hoisted_305 = {
  key: 4,
  class: "bottom"
}
const _hoisted_306 = ["disabled", "onClick"]
const _hoisted_307 = {
  key: 1,
  role: "status"
}
const _hoisted_308 = ["disabled", "onClick"]
const _hoisted_309 = ["disabled", "onClick"]
const _hoisted_310 = ["disabled", "onClick"]
const _hoisted_311 = ["disabled", "onClick"]
const _hoisted_312 = {
  key: 5,
  class: "bottom"
}
const _hoisted_313 = ["disabled", "onClick"]
const _hoisted_314 = ["disabled", "onClick"]
const _hoisted_315 = {
  key: 6,
  class: "bottom"
}
const _hoisted_316 = ["onClick"]
const _hoisted_317 = ["onClick", "disabled"]
const _hoisted_318 = {
  key: 1,
  class: "shade wait"
}
const _hoisted_319 = {
  class: "loading",
  role: "status",
  "aria-live": "polite"
}
const _hoisted_320 = { class: "journey" }
const _hoisted_321 = ["onClick"]

return function render(_ctx, _cache) {
  with (_ctx) {
    const { createElementVNode: _createElementVNode, resolveComponent: _resolveComponent, createVNode: _createVNode, toDisplayString: _toDisplayString, normalizeClass: _normalizeClass, createTextVNode: _createTextVNode, Fragment: _Fragment, openBlock: _openBlock, createElementBlock: _createElementBlock, createCommentVNode: _createCommentVNode, renderList: _renderList, createBlock: _createBlock, vModelText: _vModelText, withDirectives: _withDirectives, withModifiers: _withModifiers, vModelCheckbox: _vModelCheckbox, vModelSelect: _vModelSelect, withKeys: _withKeys, normalizeStyle: _normalizeStyle } = _Vue

    const _component_glyph = _resolveComponent("glyph")
    const _component_tile_art = _resolveComponent("tile-art")

    return (_openBlock(), _createElementBlock("div", {
      class: _normalizeClass(["scene", {still:motionOff,departing:busy,touchHome:phoneUI}]),
      "data-theme": prefs.theme
    }, [
      _createElementVNode("canvas", _hoisted_2, null, 512 /* NEED_PATCH */),
      _createElementVNode("header", { inert: !!page||busy }, [
        _createElementVNode("button", {
          class: "wood identity profile",
          "aria-label": t("本机玩家"),
          onClick: $event => (open('players'))
        }, [
          _createVNode(_component_glyph, { name: "farmer" }),
          _createElementVNode("b", null, _toDisplayString(player.name), 1 /* TEXT */),
          _createVNode(_component_glyph, { name: "down" })
        ], 8 /* PROPS */, _hoisted_4),
        _createElementVNode("div", _hoisted_5, [
          _createElementVNode("button", {
            class: "wood square music-button",
            "aria-label": t(musicLabel),
            title: t(musicLabel),
            "aria-pressed": !prefs.musicMuted,
            "data-playback": musicState,
            disabled: savingMusic,
            onClick: $event => (music(prefs.musicMuted?'unmute':'mute'))
          }, [
            _createVNode(_component_glyph, { name: prefs.musicMuted?'silent':'sound' }, null, 8 /* PROPS */, ["name"])
          ], 8 /* PROPS */, _hoisted_6),
          _createElementVNode("button", {
            class: "wood square journal-entry",
            "aria-label": t("农民成就"),
            title: t("农民成就"),
            onClick: $event => (open('journals'))
          }, [
            _createVNode(_component_glyph, { name: "trophy" })
          ], 8 /* PROPS */, _hoisted_7),
          _createElementVNode("button", {
            class: "wood square",
            "aria-label": t("更换主题"),
            title: t("更换主题"),
            onClick: $event => (open('themes'))
          }, [
            _createVNode(_component_glyph, { name: "sun" })
          ], 8 /* PROPS */, _hoisted_8),
          _createElementVNode("button", {
            class: _normalizeClass(["wood square", {'update-ready':update?.state==='ready'}]),
            "aria-label": t("启动设置"),
            title: t("启动设置"),
            onClick: $event => (open('options'))
          }, [
            _createVNode(_component_glyph, { name: "gear" })
          ], 10 /* CLASS, PROPS */, _hoisted_9)
        ])
      ], 8 /* PROPS */, _hoisted_3),
      _createElementVNode("main", { inert: !!page||busy }, [
        _createElementVNode("canvas", _hoisted_11, null, 512 /* NEED_PATCH */),
        _createElementVNode("div", _hoisted_12, [
          (kind==='lan'||kind==='save')
            ? (_openBlock(), _createElementBlock("div", _hoisted_13, [
                _createElementVNode("button", {
                  class: "wood current",
                  onClick: $event => (open(kind==='lan'?'rooms':'farms')),
                  title: displayTarget
                }, [
                  _createVNode(_component_glyph, { name: kind==='lan'?'lan':'farm' }, null, 8 /* PROPS */, ["name"]),
                  _createElementVNode("span", _hoisted_15, [
                    _createElementVNode("small", null, [
                      _createTextVNode(_toDisplayString(t(kind==='save'?'我的农场':kind==='lan'?'联机农场':'新农场')), 1 /* TEXT */),
                      targetFarmer
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 0 }, [
                            _createTextVNode(" · " + _toDisplayString(targetFarmer), 1 /* TEXT */)
                          ], 64 /* STABLE_FRAGMENT */))
                        : _createCommentVNode("v-if", true)
                    ]),
                    _createElementVNode("strong", null, _toDisplayString(displayTarget), 1 /* TEXT */)
                  ]),
                  _createVNode(_component_glyph, { name: "down" })
                ], 8 /* PROPS */, _hoisted_14),
                _createElementVNode("button", {
                  class: "go",
                  onClick: start,
                  disabled: busy,
                  "aria-label": t(kind==='save'?'继续游戏':'加入房间')
                }, [
                  _createVNode(_component_glyph, { name: "play" }),
                  _createElementVNode("span", _hoisted_17, _toDisplayString(t(kind==='save'?'继续游戏':'加入房间')), 1 /* TEXT */)
                ], 8 /* PROPS */, _hoisted_16)
              ]))
            : _createCommentVNode("v-if", true),
          _createElementVNode("div", _hoisted_18, [
            _createElementVNode("button", {
              class: "wood",
              "aria-label": t("新建农场"),
              onClick: createFarmInGame
            }, [
              _createVNode(_component_glyph, { name: "sprout" }),
              _createElementVNode("span", _hoisted_20, _toDisplayString(t("新建农场")), 1 /* TEXT */)
            ], 8 /* PROPS */, _hoisted_19),
            _createElementVNode("button", {
              class: "wood",
              "aria-label": t("我的存档"),
              title: t("我的存档"),
              onClick: $event => (open('farms'))
            }, [
              _createVNode(_component_glyph, { name: "farm" }),
              _createElementVNode("span", _hoisted_22, _toDisplayString(t(headings.farms,true)), 1 /* TEXT */)
            ], 8 /* PROPS */, _hoisted_21),
            _createElementVNode("button", {
              class: "wood",
              "aria-label": t("联机大厅"),
              title: t("联机大厅"),
              onClick: $event => (open('rooms'))
            }, [
              _createVNode(_component_glyph, { name: "lan" }),
              _createElementVNode("span", _hoisted_24, _toDisplayString(t("联机大厅")), 1 /* TEXT */)
            ], 8 /* PROPS */, _hoisted_23)
          ])
        ])
      ], 8 /* PROPS */, _hoisted_10),
      _createElementVNode("footer", null, [
        _cache[0] || (_cache[0] = _createElementVNode("span", null, "Stardew Valley 1.6.15", -1 /* CACHED */)),
        _createElementVNode("span", null, "Unified " + _toDisplayString(clientVersion) + " · " + _toDisplayString(platformLabel), 1 /* TEXT */)
      ]),
      page
        ? (_openBlock(), _createElementBlock("div", {
            key: 0,
            class: "shade",
            onClick: _withModifiers(close, ["self"])
          }, [
            _createElementVNode("section", {
              class: _normalizeClass(["panel dialog", {modpanel:page==='mods'}]),
              "data-page": page,
              role: "dialog",
              tabindex: "-1",
              inert: busy,
              "aria-modal": "true",
              "aria-label": headings[page]
            }, [
              _createElementVNode("div", _hoisted_27, [
                _createElementVNode("h2", null, [
                  _createVNode(_component_glyph, { name: pageIcon }, null, 8 /* PROPS */, ["name"]),
                  _createTextVNode(_toDisplayString(t(headings[page])), 1 /* TEXT */)
                ]),
                _createElementVNode("button", {
                  class: "square close",
                  "aria-label": t("关闭"),
                  onClick: close,
                  disabled: busy
                }, [
                  _createVNode(_component_glyph, { name: "close" })
                ], 8 /* PROPS */, _hoisted_28)
              ]),
              _createElementVNode("div", _hoisted_29, [
                (page==='players')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 0 }, [
                      _createElementVNode("div", _hoisted_30, [
                        _createElementVNode("b", null, _toDisplayString(t("本机玩家")), 1 /* TEXT */),
                        _createElementVNode("small", null, _toDisplayString(prefs.players.length) + " / 16", 1 /* TEXT */)
                      ]),
                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(prefs.players, (p) => {
                        return (_openBlock(), _createElementBlock("button", {
                          class: "row",
                          key: p.id,
                          onClick: $event => (preference('player',p.id))
                        }, [
                          _createVNode(_component_glyph, { name: "farmer" }),
                          _createElementVNode("span", null, _toDisplayString(p.name), 1 /* TEXT */),
                          (p.id===prefs.player)
                            ? (_openBlock(), _createBlock(_component_glyph, {
                                key: 0,
                                name: "check"
                              }))
                            : _createCommentVNode("v-if", true)
                        ], 8 /* PROPS */, _hoisted_31))
                      }), 128 /* KEYED_FRAGMENT */)),
                      _createElementVNode("form", {
                        class: "inline",
                        onSubmit: _withModifiers($event => (preference('new-player',playerName)), ["prevent"])
                      }, [
                        _withDirectives(_createElementVNode("input", {
                          "onUpdate:modelValue": $event => ((playerName) = $event),
                          maxlength: "24",
                          placeholder: t("玩家昵称"),
                          "aria-label": t("玩家昵称")
                        }, null, 8 /* PROPS */, _hoisted_33), [
                          [
                            _vModelText,
                            playerName,
                            void 0,
                            { trim: true }
                          ]
                        ]),
                        _createElementVNode("button", {
                          type: "button",
                          class: "link",
                          disabled: !playerName,
                          onClick: $event => (preference('rename-player',playerName))
                        }, _toDisplayString(t("改名")), 9 /* TEXT, PROPS */, _hoisted_34),
                        _createElementVNode("button", {
                          class: "go",
                          disabled: !playerName
                        }, _toDisplayString(t("添加玩家")), 9 /* TEXT, PROPS */, _hoisted_35)
                      ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_32),
                      _createElementVNode("h3", null, _toDisplayString(t("常用农民")), 1 /* TEXT */),
                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(boundFarmers, ([host,person]) => {
                        return (_openBlock(), _createElementBlock("div", {
                          class: "row",
                          key: host
                        }, [
                          _createVNode(_component_glyph, { name: "farm" }),
                          _createElementVNode("span", null, [
                            _createTextVNode(_toDisplayString(person.name) + " · " + _toDisplayString(person.farm), 1 /* TEXT */),
                            _createElementVNode("small", null, _toDisplayString(host), 1 /* TEXT */)
                          ]),
                          _createElementVNode("button", {
                            class: "link",
                            onClick: $event => (preference('forget','',host))
                          }, _toDisplayString(t("解除绑定")), 9 /* TEXT, PROPS */, _hoisted_36)
                        ]))
                      }), 128 /* KEYED_FRAGMENT */)),
                      _createElementVNode("p", _hoisted_37, _toDisplayString(t("联机后记住你用过的农民。下次进同一个房间，优先显示该农民。仅保存在本机。")), 1 /* TEXT */)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='themes')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 1 }, [
                      _createElementVNode("div", _hoisted_38, [
                        (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(themes, ([key,name]) => {
                          return (_openBlock(), _createElementBlock("button", {
                            key: key,
                            class: _normalizeClass(["theme-card", key]),
                            "aria-pressed": prefs.theme===key,
                            onClick: $event => (preference('theme',key))
                          }, [
                            _createVNode(_component_tile_art, { theme: key }, null, 8 /* PROPS */, ["theme"]),
                            _createElementVNode("strong", null, _toDisplayString(t(name)), 1 /* TEXT */),
                            (prefs.theme===key)
                              ? (_openBlock(), _createBlock(_component_glyph, {
                                  key: 0,
                                  name: "check"
                                }))
                              : _createCommentVNode("v-if", true)
                          ], 10 /* CLASS, PROPS */, _hoisted_39))
                        }), 128 /* KEYED_FRAGMENT */))
                      ]),
                      _createElementVNode("label", _hoisted_40, [
                        _createElementVNode("span", null, _toDisplayString(t("动态背景")), 1 /* TEXT */),
                        _withDirectives(_createElementVNode("input", {
                          type: "checkbox",
                          "onUpdate:modelValue": $event => ((motion) = $event),
                          onChange: saveMotion
                        }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_41), [
                          [_vModelCheckbox, motion]
                        ])
                      ])
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='newfarm')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 2 }, [
                      _createElementVNode("div", _hoisted_42, [
                        _createElementVNode("b", null, _toDisplayString(t("选择农场地图")), 1 /* TEXT */),
                        _createElementVNode("small", null, _toDisplayString(farmChoices.length), 1 /* TEXT */)
                      ]),
                      _createElementVNode("div", _hoisted_43, [
                        (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(farmChoices, (f, i) => {
                          return (_openBlock(), _createElementBlock("button", {
                            class: _normalizeClass(["farm-card", {extension:f.pack}]),
                            key: f.key,
                            "aria-pressed": selectedFarmMap===f.key,
                            onClick: $event => (chooseMap(f))
                          }, [
                            _createVNode(_component_tile_art, { farm: f.pack?'Custom':f.type }, null, 8 /* PROPS */, ["farm"]),
                            _createElementVNode("span", null, [
                              _createElementVNode("strong", null, _toDisplayString(f.pack?f.name:t(f.name)), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(f.pack?f.detail:t(f.detail)), 1 /* TEXT */)
                            ]),
                            (selectedFarmMap===f.key)
                              ? (_openBlock(), _createBlock(_component_glyph, {
                                  key: 0,
                                  name: "check"
                                }))
                              : _createCommentVNode("v-if", true)
                          ], 10 /* CLASS, PROPS */, _hoisted_44))
                        }), 128 /* KEYED_FRAGMENT */))
                      ]),
                      (!layout)
                        ? (_openBlock(), _createElementBlock("p", _hoisted_45, _toDisplayString(t("之前选择的地图已不可用，请重新选择。")), 1 /* TEXT */))
                        : (layout.type==='Custom')
                          ? (_openBlock(), _createElementBlock("p", _hoisted_46, _toDisplayString(t("动态地图需要在创建角色时确认。已为你选好地图包。")), 1 /* TEXT */))
                          : (layout?.pack)
                            ? (_openBlock(), _createElementBlock("p", _hoisted_47, _toDisplayString(t("地图包和前置会自动启用。")), 1 /* TEXT */))
                            : _createCommentVNode("v-if", true)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='invite')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 3 }, [
                      _createElementVNode("div", _hoisted_48, [
                        _createVNode(_component_glyph, { name: "lan" }),
                        _createElementVNode("b", null, _toDisplayString(target), 1 /* TEXT */)
                      ]),
                      _createElementVNode("p", _hoisted_49, _toDisplayString(t("来自房主的签名整合包")), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_50, _toDisplayString(url), 1 /* TEXT */),
                      _createElementVNode("h3", null, _toDisplayString(t("公钥指纹")), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_51, _toDisplayString(pin), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_52, _toDisplayString(t("请与房主核对指纹。包内的代码模组将随游戏运行。")), 1 /* TEXT */)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='farms')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 4 }, [
                      _createElementVNode("div", _hoisted_53, [
                        _createElementVNode("b", null, _toDisplayString(t("本机存档 ·")) + _toDisplayString(model.saves.length), 1 /* TEXT */),
                        _createElementVNode("button", {
                          class: "link",
                          onClick: reload
                        }, [
                          _createVNode(_component_glyph, { name: "refresh" }),
                          _createTextVNode(_toDisplayString(t("刷新")), 1 /* TEXT */)
                        ], 8 /* PROPS */, _hoisted_54)
                      ]),
                      _createElementVNode("button", {
                        class: "row new-row",
                        onClick: createFarmInGame,
                        disabled: busy
                      }, [
                        _createVNode(_component_glyph, { name: "sprout" }),
                        _createElementVNode("span", null, [
                          _createElementVNode("strong", null, _toDisplayString(t("新建农场")), 1 /* TEXT */),
                          _createElementVNode("small", null, _toDisplayString(t("选择地图，搭配模组")), 1 /* TEXT */)
                        ]),
                        _createVNode(_component_glyph, { name: "next" })
                      ], 8 /* PROPS */, _hoisted_55),
                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(model.saves, (farm) => {
                        return (_openBlock(), _createElementBlock("div", {
                          key: farm.id,
                          class: "shelf"
                        }, [
                          _createElementVNode("button", {
                            class: "row",
                            onClick: $event => (playFarm(farm.id)),
                            disabled: busy
                          }, [
                            _createVNode(_component_glyph, { name: "farm" }),
                            _createElementVNode("span", null, [
                              _createElementVNode("strong", null, _toDisplayString(farmName(farm.id)), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(date(farm.modified)) + " · " + _toDisplayString(profileCount('save:'+farm.id)), 1 /* TEXT */)
                            ]),
                            _createElementVNode("b", null, _toDisplayString(t("进入")), 1 /* TEXT */),
                            _createVNode(_component_glyph, { name: "play" })
                          ], 8 /* PROPS */, _hoisted_56),
                          _createElementVNode("button", {
                            class: "link",
                            onClick: $event => (configureFarm(farm.id)),
                            disabled: busy,
                            "aria-label": t('设置 '+farmName(farm.id))
                          }, [
                            _createVNode(_component_glyph, { name: "gear" }),
                            _createTextVNode(_toDisplayString(t("模组设置")), 1 /* TEXT */)
                          ], 8 /* PROPS */, _hoisted_57)
                        ]))
                      }), 128 /* KEYED_FRAGMENT */)),
                      (!model.saves.length)
                        ? (_openBlock(), _createElementBlock("p", _hoisted_58, _toDisplayString(t("还没有存档。从一片土地开始吧。")), 1 /* TEXT */))
                        : (_openBlock(), _createElementBlock("p", _hoisted_59, _toDisplayString(t("点击农场直接使用它上次保存的配置进入；想换模组时单独打开「模组设置」。")), 1 /* TEXT */))
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='hosting')
                  ? (_openBlock(), _createElementBlock("section", _hoisted_60, [
                      (!hosted)
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 0 }, [
                            (!panelCheck)
                              ? (_openBlock(), _createElementBlock("form", {
                                  key: 0,
                                  onSubmit: _withModifiers($event => (panelAction('probe')), ["prevent"]),
                                  class: "host-form"
                                }, [
                                  _createElementVNode("label", _hoisted_62, _toDisplayString(t("服务器地址与面板端口")), 1 /* TEXT */),
                                  _withDirectives(_createElementVNode("input", {
                                    id: "hostAddress",
                                    "onUpdate:modelValue": $event => ((panelHost) = $event),
                                    placeholder: "farm.home.arpa:8462",
                                    maxlength: "267",
                                    autocapitalize: "off",
                                    spellcheck: "false",
                                    disabled: panelBusy
                                  }, null, 8 /* PROPS */, _hoisted_63), [
                                    [
                                      _vModelText,
                                      panelHost,
                                      void 0,
                                      { trim: true }
                                    ]
                                  ]),
                                  _createElementVNode("small", null, _toDisplayString(t("使用 HTTPS 连接。只填写主机名时使用 8462 端口。")), 1 /* TEXT */),
                                  _createElementVNode("button", {
                                    class: "go",
                                    disabled: panelBusy||!panelHost
                                  }, _toDisplayString(t("检查服务器")), 9 /* TEXT, PROPS */, _hoisted_64)
                                ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_61))
                              : (_openBlock(), _createElementBlock("form", {
                                  key: 1,
                                  class: "host-form",
                                  onSubmit: _withModifiers($event => (panelAction('login')), ["prevent"])
                                }, [
                                  _createElementVNode("div", _hoisted_66, [
                                    _createElementVNode("strong", null, _toDisplayString(panelHost), 1 /* TEXT */),
                                    _createElementVNode("button", {
                                      class: "link",
                                      type: "button",
                                      onClick: $event => {panelPass='';panelCheck=null},
                                      disabled: panelBusy
                                    }, _toDisplayString(t("换服务器")), 9 /* TEXT, PROPS */, _hoisted_67)
                                  ]),
                                  (!panelCheck.known)
                                    ? (_openBlock(), _createElementBlock("small", _hoisted_68, _toDisplayString(t("首次连接，请与管理员核对证书 SHA-256 指纹。")), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true),
                                  (!panelCheck.known)
                                    ? (_openBlock(), _createElementBlock("code", _hoisted_69, _toDisplayString(panelCheck.pin), 1 /* TEXT */))
                                    : (_openBlock(), _createElementBlock("small", _hoisted_70, _toDisplayString(t("已核对绑定证书")), 1 /* TEXT */)),
                                  _withDirectives(_createElementVNode("input", {
                                    autocomplete: "username",
                                    autocapitalize: "off",
                                    spellcheck: "false",
                                    "onUpdate:modelValue": $event => ((panelUser) = $event),
                                    placeholder: t("面板账号"),
                                    maxlength: "32"
                                  }, null, 8 /* PROPS */, _hoisted_71), [
                                    [
                                      _vModelText,
                                      panelUser,
                                      void 0,
                                      { trim: true }
                                    ]
                                  ]),
                                  _withDirectives(_createElementVNode("input", {
                                    autocomplete: "current-password",
                                    type: "password",
                                    "onUpdate:modelValue": $event => ((panelPass) = $event),
                                    placeholder: t("密码"),
                                    maxlength: "256"
                                  }, null, 8 /* PROPS */, _hoisted_72), [
                                    [_vModelText, panelPass]
                                  ]),
                                  _createElementVNode("button", {
                                    class: "go",
                                    disabled: panelBusy||!panelUser||!panelPass
                                  }, _toDisplayString(t(t(panelCheck.known?'登录':'确认指纹并登录'))), 9 /* TEXT, PROPS */, _hoisted_73)
                                ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_65))
                          ], 64 /* STABLE_FRAGMENT */))
                        : (_openBlock(), _createElementBlock(_Fragment, { key: 1 }, [
                            _createElementVNode("div", _hoisted_74, [
                              _createElementVNode("strong", null, _toDisplayString(hosted.user.name) + " · " + _toDisplayString(panelHost), 1 /* TEXT */),
                              _createElementVNode("button", {
                                class: "link",
                                disabled: panelBusy,
                                onClick: $event => (panelAction('logout'))
                              }, _toDisplayString(t("退出登录")), 9 /* TEXT, PROPS */, _hoisted_75)
                            ]),
                            hostCreate
                              ? (_openBlock(), _createElementBlock("form", {
                                  key: 0,
                                  class: "host-form",
                                  onSubmit: _withModifiers($event => (panelAction('create')), ["prevent"])
                                }, [
                                  _withDirectives(_createElementVNode("input", {
                                    "onUpdate:modelValue": $event => ((hostName) = $event),
                                    placeholder: t("农场名，限 12 个汉字或字母数字"),
                                    maxlength: "12"
                                  }, null, 8 /* PROPS */, _hoisted_77), [
                                    [
                                      _vModelText,
                                      hostName,
                                      void 0,
                                      { trim: true }
                                    ]
                                  ]),
                                  _createElementVNode("label", _hoisted_78, [
                                    _createTextVNode(_toDisplayString(t("农场地图")), 1 /* TEXT */),
                                    _withDirectives(_createElementVNode("select", {
                                      "onUpdate:modelValue": $event => ((hostLayout) = $event)
                                    }, [
                                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(hosted.layouts, (layout, i) => {
                                        return (_openBlock(), _createElementBlock("option", {
                                          value: layout,
                                          key: layout
                                        }, _toDisplayString(t(t(['标准','河边','森林','山顶','荒野','四角','海滩','草原'][i]||layout))), 9 /* TEXT, PROPS */, _hoisted_80))
                                      }), 128 /* KEYED_FRAGMENT */))
                                    ], 8 /* PROPS */, _hoisted_79), [
                                      [_vModelSelect, hostLayout]
                                    ])
                                  ]),
                                  _createElementVNode("label", _hoisted_81, [
                                    _createTextVNode(_toDisplayString(t("玩家小屋")), 1 /* TEXT */),
                                    _withDirectives(_createElementVNode("select", {
                                      "onUpdate:modelValue": $event => ((hostCabins) = $event)
                                    }, [
                                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(7, (n) => {
                                        return (_openBlock(), _createElementBlock("option", {
                                          key: n,
                                          value: n
                                        }, _toDisplayString(n), 9 /* TEXT, PROPS */, _hoisted_83))
                                      }), 128 /* KEYED_FRAGMENT */))
                                    ], 8 /* PROPS */, _hoisted_82), [
                                      [
                                        _vModelSelect,
                                        hostCabins,
                                        void 0,
                                        { number: true }
                                      ]
                                    ])
                                  ]),
                                  _createElementVNode("small", null, _toDisplayString(t("首次加入时生成，空服暂停。新农场独立保存。")), 1 /* TEXT */),
                                  _createElementVNode("button", {
                                    class: "go",
                                    disabled: panelBusy||!hostName
                                  }, _toDisplayString(t("创建并开服")), 9 /* TEXT, PROPS */, _hoisted_84)
                                ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_76))
                              : (_openBlock(), _createElementBlock(_Fragment, { key: 1 }, [
                                  _createElementVNode("div", _hoisted_85, [
                                    (hosted.user.role==='owner')
                                      ? (_openBlock(), _createElementBlock("button", {
                                          key: 0,
                                          class: "go",
                                          onClick: $event => (hostCreate=true),
                                          disabled: panelBusy
                                        }, _toDisplayString(t("新建服务器农场")), 9 /* TEXT, PROPS */, _hoisted_86))
                                      : _createCommentVNode("v-if", true),
                                    _createElementVNode("button", {
                                      class: "link",
                                      onClick: $event => (panelAction('status')),
                                      disabled: panelBusy
                                    }, [
                                      _createVNode(_component_glyph, { name: "refresh" }),
                                      _createTextVNode(_toDisplayString(t("刷新")), 1 /* TEXT */)
                                    ], 8 /* PROPS */, _hoisted_87)
                                  ]),
                                  (!hosted.farms.length)
                                    ? (_openBlock(), _createElementBlock("small", _hoisted_88, _toDisplayString(t("面板里还没有农场。")), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true),
                                  (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(hosted.farms, (f) => {
                                    return (_openBlock(), _createElementBlock("div", {
                                      class: "row",
                                      key: f.id
                                    }, [
                                      _createVNode(_component_glyph, { name: "farm" }),
                                      _createElementVNode("span", null, [
                                        _createElementVNode("strong", null, _toDisplayString(f.label), 1 /* TEXT */),
                                        _createElementVNode("small", null, _toDisplayString(t(t(f.pack?'签名模组 · 自动同步':'原版规则'))) + " · " + _toDisplayString(f.port), 1 /* TEXT */)
                                      ]),
                                      (f.running)
                                        ? (_openBlock(), _createElementBlock("button", {
                                            key: 0,
                                            class: "go",
                                            disabled: panelBusy||hosted.user.role==='viewer',
                                            onClick: $event => (enterHosted(f))
                                          }, _toDisplayString(t("进入")), 9 /* TEXT, PROPS */, _hoisted_89))
                                        : (['owner','manager'].includes(hosted.user.role))
                                          ? (_openBlock(), _createElementBlock("button", {
                                              key: 1,
                                              class: "link",
                                              disabled: panelBusy,
                                              onClick: $event => (panelAction('start',f.id))
                                            }, _toDisplayString(t("开服")), 9 /* TEXT, PROPS */, _hoisted_90))
                                          : (_openBlock(), _createElementBlock("small", _hoisted_91, _toDisplayString(t("已停服")), 1 /* TEXT */))
                                    ]))
                                  }), 128 /* KEYED_FRAGMENT */))
                                ], 64 /* STABLE_FRAGMENT */))
                          ], 64 /* STABLE_FRAGMENT */)),
                      panelBusy
                        ? (_openBlock(), _createElementBlock("p", _hoisted_92, _toDisplayString(t("正在连接面板…")), 1 /* TEXT */))
                        : _createCommentVNode("v-if", true)
                    ]))
                  : _createCommentVNode("v-if", true),
                (page==='rooms')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 6 }, [
                      _createElementVNode("button", {
                        class: "row",
                        onClick: $event => (open('hosting'))
                      }, [
                        _createVNode(_component_glyph, { name: "lock" }),
                        _createElementVNode("span", null, [
                          _createElementVNode("strong", null, _toDisplayString(t("私人托管")), 1 /* TEXT */),
                          _createElementVNode("small", null, _toDisplayString(t(panelHost||t('绑定面板，登录后加入或创建农场'))), 1 /* TEXT */)
                        ]),
                        _createVNode(_component_glyph, { name: "next" })
                      ], 8 /* PROPS */, _hoisted_93),
                      (model.room)
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 0,
                            class: "row",
                            onClick: $event => (pick('lan',model.room.host))
                          }, [
                            _createVNode(_component_glyph, { name: "sprout" }),
                            _createElementVNode("span", null, [
                              _createElementVNode("strong", null, _toDisplayString(model.room.name), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t("加入时自动同步必需模组")), 1 /* TEXT */),
                              (model.bindings?.[model.room.host])
                                ? (_openBlock(), _createElementBlock("small", _hoisted_95, _toDisplayString(model.bindings[model.room.host].name), 1 /* TEXT */))
                                : _createCommentVNode("v-if", true)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_94))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("div", _hoisted_96, [
                        _createElementVNode("b", null, _toDisplayString(t("同一局域网")), 1 /* TEXT */),
                        _createElementVNode("button", {
                          class: "link",
                          onClick: discover,
                          disabled: looking
                        }, [
                          _createVNode(_component_glyph, { name: "refresh" }),
                          _createTextVNode(_toDisplayString(t(looking?'查找中…':'重新查找')), 1 /* TEXT */)
                        ], 8 /* PROPS */, _hoisted_97)
                      ]),
                      (!rooms.length)
                        ? (_openBlock(), _createElementBlock("p", _hoisted_98, _toDisplayString(t(looking?'正在查找已开放的农场…':'没有发现开放的农场。确认连接相同的网络，或在下面输入地址。')), 1 /* TEXT */))
                        : _createCommentVNode("v-if", true),
                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(rooms, (host) => {
                        return (_openBlock(), _createElementBlock("button", {
                          class: "row",
                          key: host,
                          onClick: $event => (pick('lan',host))
                        }, [
                          _createVNode(_component_glyph, { name: "lan" }),
                          _createElementVNode("span", null, [
                            _createElementVNode("strong", null, _toDisplayString(host), 1 /* TEXT */),
                            _createElementVNode("small", null, _toDisplayString(t("原版局域网 · UDP 24642")), 1 /* TEXT */)
                          ]),
                          _createVNode(_component_glyph, { name: "next" })
                        ], 8 /* PROPS */, _hoisted_99))
                      }), 128 /* KEYED_FRAGMENT */)),
                      _createElementVNode("label", _hoisted_100, _toDisplayString(t("房间地址或 Unified 邀请")), 1 /* TEXT */),
                      _createElementVNode("form", {
                        class: "inline",
                        onSubmit: _withModifiers(enterRoom, ["prevent"])
                      }, [
                        _withDirectives(_createElementVNode("input", {
                          id: "roomInput",
                          autocomplete: "off",
                          autocapitalize: "off",
                          spellcheck: "false",
                          "onUpdate:modelValue": $event => ((address) = $event),
                          placeholder: t("IP、域名、地址:端口或邀请"),
                          maxlength: "3072"
                        }, null, 8 /* PROPS */, _hoisted_102), [
                          [
                            _vModelText,
                            address,
                            void 0,
                            { trim: true }
                          ]
                        ]),
                        _createElementVNode("button", {
                          class: "go",
                          disabled: !address
                        }, _toDisplayString(t("选用")), 9 /* TEXT, PROPS */, _hoisted_103)
                      ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_101),
                      (model.dedicated===true)
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 2,
                            class: "row",
                            onClick: $event => (send('dedicated'))
                          }, [
                            _createVNode(_component_glyph, { name: "import" }),
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("导入专用服连接文件")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t("Unified Modded · 本机或本地隧道")), 1 /* TEXT */)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_104))
                        : _createCommentVNode("v-if", true),
                      (recent.length)
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 3 }, [
                            _createElementVNode("label", null, _toDisplayString(t("最近选择")), 1 /* TEXT */),
                            (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(recent, (host) => {
                              return (_openBlock(), _createElementBlock("button", {
                                class: "row",
                                key: host,
                                onClick: $event => (pick('lan',host))
                              }, [
                                _createVNode(_component_glyph, { name: "clock" }),
                                _createElementVNode("span", null, [
                                  _createTextVNode(_toDisplayString(host), 1 /* TEXT */),
                                  (model.bindings?.[host])
                                    ? (_openBlock(), _createElementBlock("small", _hoisted_106, _toDisplayString(model.bindings[host].name) + " · " + _toDisplayString(model.bindings[host].farm), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true)
                                ]),
                                _createVNode(_component_glyph, { name: "next" })
                              ], 8 /* PROPS */, _hoisted_105))
                            }), 128 /* KEYED_FRAGMENT */))
                          ], 64 /* STABLE_FRAGMENT */))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("p", _hoisted_107, _toDisplayString(t("原版房间在游戏里选择角色。带整合包的邀请只需首次核对指纹，下次选择同一地址会自动检查更新。")), 1 /* TEXT */)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='dedicated' && connection)
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 7 }, [
                      _createElementVNode("div", _hoisted_108, [
                        _createVNode(_component_glyph, { name: "lan" }),
                        _createElementVNode("b", null, _toDisplayString(t("本机端口")) + _toDisplayString(connection.port), 1 /* TEXT */)
                      ]),
                      _createElementVNode("p", _hoisted_109, _toDisplayString(t("必需模组来自")) + _toDisplayString(connection.origin) + _toDisplayString(t("。将使用独立配置，保留其他农场的选择。")), 1 /* TEXT */),
                      _createElementVNode("h3", null, _toDisplayString(t("公钥指纹")), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_110, _toDisplayString(connection.pin), 1 /* TEXT */),
                      _createElementVNode("h3", null, _toDisplayString(t("固定清单摘要")), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_111, _toDisplayString(connection.hash), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_112, _toDisplayString(t("请与房主核对指纹。包内的代码模组将随游戏运行。")), 1 /* TEXT */)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='mods')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 8 }, [
                      _createElementVNode("div", _hoisted_113, [
                        _createVNode(_component_glyph, { name: "pin" }),
                        _createElementVNode("b", null, _toDisplayString(displayTarget), 1 /* TEXT */),
                        (kind==='create')
                          ? (_openBlock(), _createElementBlock("small", _hoisted_114, _toDisplayString(t("新档专用")), 1 /* TEXT */))
                          : _createCommentVNode("v-if", true)
                      ]),
                      _createElementVNode("nav", {
                        class: "tabs modtabs",
                        "aria-label": t("模组管理")
                      }, [
                        _createElementVNode("button", {
                          class: _normalizeClass({active:tab==='local'}),
                          onClick: $event => (selectTab('local'))
                        }, _toDisplayString(t("本地模组")), 11 /* TEXT, CLASS, PROPS */, _hoisted_116),
                        _createElementVNode("button", {
                          class: _normalizeClass({active:tab==='find'}),
                          onClick: $event => (selectTab('find'))
                        }, _toDisplayString(t("找模组")), 11 /* TEXT, CLASS, PROPS */, _hoisted_117),
                        phoneUI
                          ? (_openBlock(), _createElementBlock("button", {
                              key: 0,
                              class: _normalizeClass({active:tab==='keys'}),
                              onClick: $event => (selectTab('keys'))
                            }, _toDisplayString(t("快捷键")), 11 /* TEXT, CLASS, PROPS */, _hoisted_118))
                          : _createCommentVNode("v-if", true),
                        _createElementVNode("button", {
                          class: _normalizeClass({active:tab==='remote'}),
                          onClick: $event => (selectTab('remote'))
                        }, _toDisplayString(t("签名整合包")), 11 /* TEXT, CLASS, PROPS */, _hoisted_119)
                      ], 8 /* PROPS */, _hoisted_115),
                      (tab==='local'||tab==='find')
                        ? (_openBlock(), _createElementBlock("div", _hoisted_120, [
                            _withDirectives(_createElementVNode("input", {
                              type: "search",
                              "onUpdate:modelValue": $event => ((query) = $event),
                              onInput: resetSearch,
                              maxlength: "80",
                              placeholder: t("中文、英文、模组号或 ID"),
                              "aria-label": t("查找模组"),
                              onKeyup: _withKeys($event => (tab==='find'&&showUnverified&&search()), ["enter"])
                            }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_121), [
                              [_vModelText, query]
                            ]),
                            (tab==='local')
                              ? (_openBlock(), _createElementBlock("button", {
                                  key: 0,
                                  class: "link zip",
                                  onClick: $event => (selectTab('find'))
                                }, [
                                  _createVNode(_component_glyph, { name: "import" }),
                                  _createTextVNode(_toDisplayString(t("导入")), 1 /* TEXT */)
                                ], 8 /* PROPS */, _hoisted_122))
                              : showUnverified
                                ? (_openBlock(), _createElementBlock("button", {
                                    key: 1,
                                    class: "go",
                                    onClick: search,
                                    disabled: !query.trim()||searching
                                  }, _toDisplayString(t("搜 Nexus")), 9 /* TEXT, PROPS */, _hoisted_123))
                                : (_openBlock(), _createElementBlock("button", {
                                    key: 2,
                                    class: "link",
                                    onClick: $event => (loadCatalog(true)),
                                    disabled: catalogBusy
                                  }, [
                                    _createVNode(_component_glyph, { name: "refresh" }),
                                    _createTextVNode(_toDisplayString(t("刷新目录")), 1 /* TEXT */)
                                  ], 8 /* PROPS */, _hoisted_124))
                          ]))
                        : _createCommentVNode("v-if", true),
                      (tab==='local')
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 1 }, [
                            _createElementVNode("div", _hoisted_125, [
                              _createElementVNode("b", null, _toDisplayString(t("已选")) + _toDisplayString(chosen.length) + _toDisplayString(t("项")), 1 /* TEXT */),
                              _createElementVNode("button", {
                                class: "link",
                                onClick: reload
                              }, [
                                _createVNode(_component_glyph, { name: "refresh" }),
                                _createTextVNode(_toDisplayString(t("刷新")), 1 /* TEXT */)
                              ], 8 /* PROPS */, _hoisted_126)
                            ]),
                            mapSettings
                              ? (_openBlock(), _createElementBlock("button", {
                                  key: 0,
                                  class: "row",
                                  onClick: $event => (checkLocal(mapSettings))
                                }, [
                                  _createVNode(_component_glyph, { name: "gear" }),
                                  _createElementVNode("span", null, [
                                    _createElementVNode("strong", null, _toDisplayString(t("开启村民地图设置")), 1 /* TEXT */),
                                    _createElementVNode("small", null, _toDisplayString(t("加选 GMCM，进入地图后用 Tab 调整小地图。")), 1 /* TEXT */)
                                  ]),
                                  _createElementVNode("b", null, _toDisplayString(t("加选")), 1 /* TEXT */)
                                ], 8 /* PROPS */, _hoisted_127))
                              : _createCommentVNode("v-if", true),
                            (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(localMatches, (m) => {
                              return (_openBlock(), _createElementBlock(_Fragment, { key: m.id||m.name }, [
                                _createElementVNode("label", _hoisted_128, [
                                  _createVNode(_component_glyph, { name: "box" }),
                                  _createElementVNode("span", null, [
                                    _createElementVNode("strong", null, _toDisplayString(catalogName(m)), 1 /* TEXT */),
                                    _createElementVNode("small", null, _toDisplayString(describeMod(m)), 1 /* TEXT */)
                                  ]),
                                  (m.id&&lockedMods.has(m.id.toLowerCase()))
                                    ? (_openBlock(), _createElementBlock("small", _hoisted_129, [
                                        _createVNode(_component_glyph, { name: "lock" }),
                                        _createTextVNode(_toDisplayString(t("必需，自动包含")), 1 /* TEXT */)
                                      ]))
                                    : (m.id)
                                      ? _withDirectives((_openBlock(), _createElementBlock("input", {
                                          key: 1,
                                          type: "checkbox",
                                          value: m.id,
                                          "onUpdate:modelValue": $event => ((chosen) = $event)
                                        }, null, 8 /* PROPS */, _hoisted_130)), [
                                          [_vModelCheckbox, chosen]
                                        ])
                                      : _createCommentVNode("v-if", true)
                                ]),
                                (m.translatable&&m.chineseLocale==='missing')
                                  ? (_openBlock(), _createElementBlock("button", {
                                      key: 0,
                                      class: "link",
                                      onClick: $event => {translation=m;translationText='';preview=null}
                                    }, _toDisplayString(t(locales[m.id]?'更换汉化':'导入汉化')) + " · " + _toDisplayString(m.version), 9 /* TEXT, PROPS */, _hoisted_131))
                                  : _createCommentVNode("v-if", true),
                                (locales[m.id])
                                  ? (_openBlock(), _createElementBlock("button", {
                                      key: 1,
                                      class: "link",
                                      onClick: $event => {delete locales[m.id];translation=null;preview=null}
                                    }, _toDisplayString(t("恢复原文")), 9 /* TEXT, PROPS */, _hoisted_132))
                                  : _createCommentVNode("v-if", true),
                                (translation?.id===m.id&&m.id)
                                  ? (_openBlock(), _createElementBlock("section", _hoisted_133, [
                                      _createElementVNode("b", null, _toDisplayString(m.name) + " · " + _toDisplayString(m.version), 1 /* TEXT */),
                                      _createElementVNode("p", _hoisted_134, _toDisplayString(t("请粘贴与当前版本匹配的 zh.json。机翻也先对照原文预览，确认后只在启动副本中生效。")), 1 /* TEXT */),
                                      _withDirectives(_createElementVNode("textarea", {
                                        rows: "4",
                                        "aria-label": t("简中译文 JSON"),
                                        disabled: busy,
                                        "onUpdate:modelValue": $event => ((translationText) = $event),
                                        onInput: $event => (preview=null),
                                        spellcheck: "false"
                                      }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_135), [
                                        [_vModelText, translationText]
                                      ]),
                                      _createElementVNode("button", {
                                        class: "link",
                                        onClick: $event => (checkTranslation()),
                                        disabled: busy||!translationText.trim()
                                      }, _toDisplayString(t("校验并预览")), 9 /* TEXT, PROPS */, _hoisted_136),
                                      _createElementVNode("button", {
                                        class: "link",
                                        onClick: $event => {translation=null;preview=null}
                                      }, _toDisplayString(t("取消")), 9 /* TEXT, PROPS */, _hoisted_137),
                                      preview
                                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 0 }, [
                                            _createElementVNode("p", null, _toDisplayString(t("共")) + _toDisplayString(preview.count) + _toDisplayString(t("项，预览前")) + _toDisplayString(preview.lines.length) + _toDisplayString(t("项")), 1 /* TEXT */),
                                            (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(preview.lines, (line) => {
                                              return (_openBlock(), _createElementBlock("p", {
                                                class: "note",
                                                key: line.key
                                              }, [
                                                _createTextVNode(_toDisplayString(line.source), 1 /* TEXT */),
                                                _cache[1] || (_cache[1] = _createElementVNode("br", null, null, -1 /* CACHED */)),
                                                _createElementVNode("b", null, _toDisplayString(line.zh), 1 /* TEXT */)
                                              ]))
                                            }), 128 /* KEYED_FRAGMENT */)),
                                            _createElementVNode("button", {
                                              class: "go",
                                              disabled: busy,
                                              onClick: $event => (checkTranslation(true))
                                            }, _toDisplayString(t("确认使用译文")), 9 /* TEXT, PROPS */, _hoisted_138)
                                          ], 64 /* STABLE_FRAGMENT */))
                                        : _createCommentVNode("v-if", true)
                                    ]))
                                  : _createCommentVNode("v-if", true)
                              ], 64 /* STABLE_FRAGMENT */))
                            }), 128 /* KEYED_FRAGMENT */)),
                            (!model.mods.length)
                              ? (_openBlock(), _createElementBlock("p", _hoisted_139, _toDisplayString(t("还没有额外模组。在「找模组」里搜索或导入 ZIP。")), 1 /* TEXT */))
                              : _createCommentVNode("v-if", true),
                            (query&&!localMatches.length)
                              ? (_openBlock(), _createElementBlock("button", {
                                  key: 2,
                                  class: "link",
                                  onClick: $event => (selectTab('find'))
                                }, _toDisplayString(t("本机没有匹配项，去找模组")), 9 /* TEXT, PROPS */, _hoisted_140))
                              : _createCommentVNode("v-if", true),
                            _createElementVNode("p", _hoisted_141, _toDisplayString(t("只影响当前选择。会自动启用库中已有的必需前置，缺少时会在启动前告诉你。")), 1 /* TEXT */),
                            desktop
                              ? (_openBlock(), _createElementBlock("div", _hoisted_142, [
                                  _createElementVNode("button", {
                                    class: "link",
                                    onClick: $event => (send('folder'))
                                  }, [
                                    _createVNode(_component_glyph, { name: "folder" }),
                                    _createTextVNode(_toDisplayString(t("打开模组目录")), 1 /* TEXT */)
                                  ], 8 /* PROPS */, _hoisted_143),
                                  _createElementVNode("button", {
                                    class: "link",
                                    onClick: $event => (send('stardrop'))
                                  }, [
                                    _createVNode(_component_glyph, { name: "import" }),
                                    _createTextVNode(_toDisplayString(t("导入 Stardrop 配置")), 1 /* TEXT */)
                                  ], 8 /* PROPS */, _hoisted_144)
                                ]))
                              : _createCommentVNode("v-if", true),
                            (missing.length)
                              ? (_openBlock(), _createElementBlock("p", _hoisted_145, [
                                  _createTextVNode(_toDisplayString(t("找不到这些已选模组：")) + _toDisplayString(missing.join('、')) + " ", 1 /* TEXT */),
                                  _createElementVNode("button", {
                                    class: "link",
                                    onClick: clearMissing
                                  }, _toDisplayString(t("移除缺项")), 9 /* TEXT, PROPS */, _hoisted_146)
                                ]))
                              : _createCommentVNode("v-if", true)
                          ], 64 /* STABLE_FRAGMENT */))
                        : (tab==='find')
                          ? (_openBlock(), _createElementBlock(_Fragment, { key: 2 }, [
                              catalogBusy
                                ? (_openBlock(), _createElementBlock("p", _hoisted_147, _toDisplayString(t("正在核对模组目录…")), 1 /* TEXT */))
                                : (catalog?.offline)
                                  ? (_openBlock(), _createElementBlock("p", _hoisted_148, _toDisplayString(t("当前使用本地目录。联网后可刷新。")), 1 /* TEXT */))
                                  : _createCommentVNode("v-if", true),
                              (catalogPacks.length)
                                ? (_openBlock(), _createElementBlock("div", _hoisted_149, [
                                    (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(catalogPacks, (p) => {
                                      return (_openBlock(), _createElementBlock("article", {
                                        class: "shelf",
                                        key: p.id
                                      }, [
                                        _createElementVNode("div", _hoisted_150, [
                                          _createVNode(_component_glyph, { name: "sprout" }),
                                          _createElementVNode("strong", null, _toDisplayString(prefs.language==='zh'?p.titleZh:p.name), 1 /* TEXT */),
                                          _createElementVNode("small", null, "v" + _toDisplayString(p.version), 1 /* TEXT */)
                                        ]),
                                        _createElementVNode("p", null, _toDisplayString(prefs.language==='zh'?p.summaryZh:p.description), 1 /* TEXT */),
                                        _createElementVNode("details", _hoisted_151, [
                                          _createElementVNode("summary", null, _toDisplayString(p.author) + " · " + _toDisplayString(t(t('原文与前置'))), 1 /* TEXT */),
                                          _createElementVNode("p", _hoisted_152, [
                                            _createElementVNode("b", null, _toDisplayString(p.name), 1 /* TEXT */),
                                            _createTextVNode(" · " + _toDisplayString(p.description), 1 /* TEXT */)
                                          ]),
                                          (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(p.requires, (d) => {
                                            return (_openBlock(), _createElementBlock("small", { key: d.id }, _toDisplayString(dependencyTitle(d)), 1 /* TEXT */))
                                          }), 128 /* KEYED_FRAGMENT */))
                                        ]),
                                        _createElementVNode("button", {
                                          class: "go",
                                          "aria-label": t(t('下载并选用')+' · '+(prefs.language==='zh'?p.titleZh:p.name)),
                                          "data-catalog-install": p.id,
                                          disabled: busy||catalogBusy||!!url,
                                          onClick: $event => (installCatalog(p))
                                        }, [
                                          _createVNode(_component_glyph, { name: "import" }),
                                          _createElementVNode("span", null, _toDisplayString(t("下载并选用")), 1 /* TEXT */)
                                        ], 8 /* PROPS */, _hoisted_153)
                                      ]))
                                    }), 128 /* KEYED_FRAGMENT */))
                                  ]))
                                : _createCommentVNode("v-if", true),
                              (catalogPacks.length)
                                ? (_openBlock(), _createElementBlock("p", _hoisted_154, _toDisplayString(t("只为当前农场勾选，保存后生效。所需前置会自动加入。")), 1 /* TEXT */))
                                : _createCommentVNode("v-if", true),
                              _createElementVNode("div", _hoisted_155, [
                                _createElementVNode("div", _hoisted_156, [
                                  _createElementVNode("b", null, _toDisplayString(t("免登录")), 1 /* TEXT */),
                                  _createElementVNode("label", _hoisted_157, [
                                    _createVNode(_component_glyph, { name: "folder" }),
                                    _createTextVNode(_toDisplayString(t("导入 ZIP")), 1 /* TEXT */),
                                    _createElementVNode("input", {
                                      type: "file",
                                      "aria-label": t("导入 ZIP"),
                                      accept: ".zip,application/zip",
                                      onChange: $event => {importMods('zip',$event.target.files?.[0]);$event.target.value=''}
                                    }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_158)
                                  ])
                                ]),
                                (!canImportCode)
                                  ? (_openBlock(), _createElementBlock("p", _hoisted_159, _toDisplayString(t("iOS 可导入纯内容包。含 DLL 的模组需随应用构建。")), 1 /* TEXT */))
                                  : (_openBlock(), _createElementBlock("label", _hoisted_160, [
                                      _withDirectives(_createElementVNode("input", {
                                        type: "checkbox",
                                        "onUpdate:modelValue": $event => ((trustCode) = $event)
                                      }, null, 8 /* PROPS */, _hoisted_161), [
                                        [_vModelCheckbox, trustCode]
                                      ]),
                                      _createTextVNode(_toDisplayString(t("我信任文件来源，本次允许导入代码模组")), 1 /* TEXT */)
                                    ])),
                                (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(localMatches.filter(v=>v.id), (m) => {
                                  return (_openBlock(), _createElementBlock("button", {
                                    class: "row",
                                    key: m.id,
                                    onClick: $event => (checkLocal(m))
                                  }, [
                                    _createVNode(_component_glyph, { name: "box" }),
                                    _createElementVNode("span", null, [
                                      _createElementVNode("strong", null, _toDisplayString(catalogName(m)), 1 /* TEXT */),
                                      _createElementVNode("small", null, _toDisplayString(describeMod(m)), 1 /* TEXT */)
                                    ]),
                                    _createElementVNode("b", null, _toDisplayString(t(chosen.includes(m.id)?'已选':'选用')), 1 /* TEXT */)
                                  ], 8 /* PROPS */, _hoisted_162))
                                }), 128 /* KEYED_FRAGMENT */))
                              ]),
                              catalog
                                ? (_openBlock(), _createElementBlock("details", {
                                    class: "notes-index shelf",
                                    open: !!query&&!!indexResults.length,
                                    key: query?'matched':'all'
                                  }, [
                                    _createElementVNode("summary", null, _toDisplayString(t(t('中文资料库'))) + " · " + _toDisplayString(indexResults.length) + " / " + _toDisplayString(catalog.items.length), 1 /* TEXT */),
                                    _createElementVNode("p", _hoisted_164, _toDisplayString(t("资料可免登录搜索。只提供已核准版本的下载。")), 1 /* TEXT */),
                                    (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(indexResults.slice(0,catalogLimit), (m) => {
                                      return (_openBlock(), _createElementBlock("div", {
                                        key: m.nexusId,
                                        class: "source-entry"
                                      }, [
                                        _createElementVNode("b", null, _toDisplayString(m.titleZh), 1 /* TEXT */),
                                        _createTextVNode(" · #" + _toDisplayString(m.nexusId) + " ", 1 /* TEXT */),
                                        _createElementVNode("small", _hoisted_165, _toDisplayString(m.name) + " " + _toDisplayString(m.sourceVersion||''), 1 /* TEXT */),
                                        _createElementVNode("p", null, _toDisplayString(m.summaryZh), 1 /* TEXT */),
                                        _createElementVNode("details", null, [
                                          _createElementVNode("summary", null, _toDisplayString(t(t('来源与编号'))), 1 /* TEXT */),
                                          _createElementVNode("small", null, _toDisplayString(m.source), 1 /* TEXT */),
                                          (m.uniqueId)
                                            ? (_openBlock(), _createElementBlock("small", _hoisted_166, _toDisplayString(m.uniqueId), 1 /* TEXT */))
                                            : _createCommentVNode("v-if", true)
                                        ])
                                      ]))
                                    }), 128 /* KEYED_FRAGMENT */)),
                                    (catalogLimit<indexResults.length)
                                      ? (_openBlock(), _createElementBlock("button", {
                                          key: 0,
                                          class: "link",
                                          onClick: $event => (catalogLimit+=12)
                                        }, _toDisplayString(t("显示更多")), 9 /* TEXT, PROPS */, _hoisted_167))
                                      : _createCommentVNode("v-if", true)
                                  ], 8 /* PROPS */, _hoisted_163))
                                : _createCommentVNode("v-if", true),
                              _createElementVNode("label", _hoisted_168, [
                                _withDirectives(_createElementVNode("input", {
                                  type: "checkbox",
                                  "onUpdate:modelValue": $event => ((showUnverified) = $event),
                                  onChange: resetSearch
                                }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_169), [
                                  [_vModelCheckbox, showUnverified]
                                ]),
                                _createTextVNode(_toDisplayString(t("查阅未核验的 Nexus 资料（仅浏览）")), 1 /* TEXT */)
                              ]),
                              (!query)
                                ? (_openBlock(), _createElementBlock("p", _hoisted_170, _toDisplayString(t("试试「村民位置」「二次元立绘」或 239。点击搜 Nexus 后才会发送搜索词。")), 1 /* TEXT */))
                                : _createCommentVNode("v-if", true),
                              searching
                                ? (_openBlock(), _createElementBlock("p", _hoisted_171, _toDisplayString(t("正在查询 Nexus…")), 1 /* TEXT */))
                                : _createCommentVNode("v-if", true),
                              showUnverified
                                ? (_openBlock(), _createElementBlock("details", _hoisted_172, [
                                    _createElementVNode("summary", null, _toDisplayString(t("Nexus 账号权限（可选）")), 1 /* TEXT */),
                                    _createElementVNode("p", null, _toDisplayString(t("请从 Nexus 官网的 API Access 页面生成个人密钥。这里只验证一次，不保存密钥，也不代开会员。")), 1 /* TEXT */),
                                    _createElementVNode("form", {
                                      onSubmit: _withModifiers(validateNexus, ["prevent"]),
                                      autocomplete: "off"
                                    }, [
                                      _createElementVNode("input", {
                                        type: "password",
                                        name: "nexusKey",
                                        "aria-label": t("Nexus 个人 API 密钥"),
                                        autocomplete: "off",
                                        maxlength: "2048"
                                      }, null, 8 /* PROPS */, _hoisted_174),
                                      _createElementVNode("button", {
                                        class: "link",
                                        type: "submit",
                                        disabled: busy
                                      }, _toDisplayString(t("验证权限")), 9 /* TEXT, PROPS */, _hoisted_175)
                                    ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_173)
                                  ]))
                                : _createCommentVNode("v-if", true),
                              (showUnverified&&matches)
                                ? (_openBlock(), _createElementBlock(_Fragment, { key: 8 }, [
                                    _createElementVNode("div", _hoisted_176, [
                                      _createElementVNode("b", null, "Nexus · " + _toDisplayString(onlineTerm), 1 /* TEXT */),
                                      _createElementVNode("small", null, _toDisplayString(matches.length) + " / " + _toDisplayString(total), 1 /* TEXT */)
                                    ]),
                                    (!matches.length)
                                      ? (_openBlock(), _createElementBlock("p", _hoisted_177, _toDisplayString(t("没有匹配的文件。试试英文原名或编号。")), 1 /* TEXT */))
                                      : (_openBlock(), _createElementBlock("p", _hoisted_178, _toDisplayString(t("可免登录查阅，但当前来源不能证明对应文件适配本机版本。")), 1 /* TEXT */)),
                                    (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(matches, (m) => {
                                      return (_openBlock(), _createElementBlock("div", {
                                        key: m.number,
                                        class: "remoteMod"
                                      }, [
                                        _createElementVNode("button", {
                                          class: "row",
                                          onClick: $event => (files(m)),
                                          disabled: searching
                                        }, [
                                          _createElementVNode("span", null, [
                                            _createElementVNode("strong", null, _toDisplayString(m.name), 1 /* TEXT */),
                                            _createElementVNode("small", null, "#" + _toDisplayString(m.number) + " · " + _toDisplayString(m.version) + " · " + _toDisplayString(m.author), 1 /* TEXT */)
                                          ]),
                                          _createElementVNode("b", null, _toDisplayString(t("详情 / 文件")), 1 /* TEXT */),
                                          _createVNode(_component_glyph, { name: "next" })
                                        ], 8 /* PROPS */, _hoisted_179),
                                        (fileList?.mod.number===m.number)
                                          ? (_openBlock(), _createElementBlock("div", _hoisted_180, [
                                              _createElementVNode("p", _hoisted_181, _toDisplayString(t("来源：Nexus Mods · #")) + _toDisplayString(m.number) + " · " + _toDisplayString(t(m.author || '未知作者')) + " · " + _toDisplayString(t(m.version || '未知版本')), 1 /* TEXT */),
                                              _createElementVNode("p", _hoisted_182, _toDisplayString(t(m.summary || '来源暂未提供简介。')), 1 /* TEXT */),
                                              _createElementVNode("p", _hoisted_183, _toDisplayString(t("简体中文：")) + _toDisplayString(t(libraryMatch(m.number)?.chineseLocale==='present' ? '本机版本含有效 i18n/zh.json，完整度未核验。' : libraryMatch(m.number)?.chineseLocale==='missing' ? '本机版本未找到 i18n/zh.json；仍可能使用其他汉化方式。' : '未核验。搜索结果无法确认下载文件是否含汉化。')), 1 /* TEXT */),
                                              (libraryMatch(m.number))
                                                ? (_openBlock(), _createElementBlock("button", {
                                                    key: 0,
                                                    class: "link",
                                                    onClick: $event => (checkLocal(libraryMatch(m.number)))
                                                  }, _toDisplayString(t("使用本机版本")) + _toDisplayString(libraryMatch(m.number).version), 9 /* TEXT, PROPS */, _hoisted_184))
                                                : _createCommentVNode("v-if", true),
                                              (!fileList.list.length)
                                                ? (_openBlock(), _createElementBlock("p", _hoisted_185, _toDisplayString(t("当前没有公开的主文件或可选文件。")), 1 /* TEXT */))
                                                : _createCommentVNode("v-if", true),
                                              (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(fileList.list, (f) => {
                                                return (_openBlock(), _createElementBlock("p", {
                                                  key: f.id,
                                                  class: "fileline"
                                                }, [
                                                  _createElementVNode("span", null, [
                                                    _createTextVNode(_toDisplayString(f.name) + " ", 1 /* TEXT */),
                                                    _createElementVNode("small", null, _toDisplayString(f.version) + " · " + _toDisplayString(f.kb) + " KB", 1 /* TEXT */)
                                                  ]),
                                                  _createElementVNode("small", null, _toDisplayString(t("远程文件未核验，不能在这里直接下载或启用")), 1 /* TEXT */)
                                                ]))
                                              }), 128 /* KEYED_FRAGMENT */))
                                            ]))
                                          : _createCommentVNode("v-if", true)
                                      ]))
                                    }), 128 /* KEYED_FRAGMENT */))
                                  ], 64 /* STABLE_FRAGMENT */))
                                : _createCommentVNode("v-if", true)
                            ], 64 /* STABLE_FRAGMENT */))
                          : (tab==='keys')
                            ? (_openBlock(), _createElementBlock(_Fragment, { key: 3 }, [
                                _createElementVNode("div", _hoisted_186, [
                                  _createElementVNode("b", null, _toDisplayString(t(keysOverride===null?'跟随已启用模组':'自定义')) + " · " + _toDisplayString(activeKeys.length) + " / 8", 1 /* TEXT */),
                                  _createElementVNode("button", {
                                    class: "link",
                                    onClick: $event => (keysOverride=null)
                                  }, _toDisplayString(t("恢复自动")), 9 /* TEXT, PROPS */, _hoisted_187)
                                ]),
                                _createElementVNode("div", _hoisted_188, [
                                  (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(activeKeys, (key, i) => {
                                    return (_openBlock(), _createElementBlock("button", {
                                      class: "keycap",
                                      key: key,
                                      onClick: $event => (removeKey(i)),
                                      "aria-label": t('移除 '+showKey(key))
                                    }, _toDisplayString(showKey(key)) + " ×", 9 /* TEXT, PROPS */, _hoisted_189))
                                  }), 128 /* KEYED_FRAGMENT */)),
                                  (!activeKeys.length)
                                    ? (_openBlock(), _createElementBlock("p", _hoisted_190, _toDisplayString(t("未分配快捷键，游戏中会隐藏键盘按钮。")), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true)
                                ]),
                                _createElementVNode("div", _hoisted_191, [
                                  _withDirectives(_createElementVNode("select", {
                                    "aria-label": t("组合键"),
                                    "onUpdate:modelValue": $event => ((modifier) = $event)
                                  }, [
                                    _createElementVNode("option", _hoisted_193, _toDisplayString(t("单键")), 1 /* TEXT */),
                                    _cache[2] || (_cache[2] = _createElementVNode("option", { value: "LeftControl+" }, "Ctrl", -1 /* CACHED */)),
                                    _cache[3] || (_cache[3] = _createElementVNode("option", { value: "LeftShift+" }, "Shift", -1 /* CACHED */)),
                                    _cache[4] || (_cache[4] = _createElementVNode("option", { value: "LeftAlt+" }, "Alt", -1 /* CACHED */))
                                  ], 8 /* PROPS */, _hoisted_192), [
                                    [_vModelSelect, modifier]
                                  ]),
                                  _withDirectives(_createElementVNode("select", {
                                    "aria-label": t("按键"),
                                    "onUpdate:modelValue": $event => ((pickedKey) = $event)
                                  }, [
                                    (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(availableKeys, (k) => {
                                      return (_openBlock(), _createElementBlock("option", {
                                        value: k,
                                        key: k
                                      }, _toDisplayString(k), 9 /* TEXT, PROPS */, _hoisted_195))
                                    }), 128 /* KEYED_FRAGMENT */))
                                  ], 8 /* PROPS */, _hoisted_194), [
                                    [_vModelSelect, pickedKey]
                                  ]),
                                  _createElementVNode("button", {
                                    class: "go",
                                    onClick: addKey
                                  }, _toDisplayString(t("添加")), 9 /* TEXT, PROPS */, _hoisted_196)
                                ]),
                                _createElementVNode("p", _hoisted_197, _toDisplayString(t("仅对当前存档或房间生效。点时钟旁的键盘，再点或按住快捷键。背包和地图的键盘在左上角。请与模组原本的键位保持一致。")), 1 /* TEXT */),
                                _createElementVNode("p", _hoisted_198, _toDisplayString(t("启用「查询一切」会自动带上 F1。点 F1 后再点要查询的目标。点已有键帽移除，全部移除后隐藏入口。")), 1 /* TEXT */)
                              ], 64 /* STABLE_FRAGMENT */))
                            : preset
                              ? (_openBlock(), _createElementBlock(_Fragment, { key: 4 }, [
                                  _createElementVNode("h3", null, _toDisplayString(preset.name), 1 /* TEXT */),
                                  _createElementVNode("p", _hoisted_199, _toDisplayString(t("启动前会核对房间的模组清单和签名。")), 1 /* TEXT */),
                                  _createElementVNode("p", _hoisted_200, _toDisplayString(t("下载和入场请使用同一网络。如果切换了 Wi-Fi 或蜂窝网络，请返回启动器重新加入。")), 1 /* TEXT */)
                                ], 64 /* STABLE_FRAGMENT */))
                              : (_openBlock(), _createElementBlock(_Fragment, { key: 5 }, [
                                  _createElementVNode("p", _hoisted_201, _toDisplayString(t("适用于房主分享的 Unified 附加模组包。无需登录。请向房主核对公钥指纹，只使用可信来源。")), 1 /* TEXT */),
                                  (serverMods.length)
                                    ? (_openBlock(), _createElementBlock("p", _hoisted_202, _toDisplayString(t("上次校验的必需模组 ·")) + _toDisplayString(serverMods.join('、')), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true),
                                  _createElementVNode("label", null, [
                                    _createTextVNode(_toDisplayString(t("资源地址")), 1 /* TEXT */),
                                    _withDirectives(_createElementVNode("input", {
                                      type: "url",
                                      "onUpdate:modelValue": $event => ((url) = $event),
                                      placeholder: "https://example.org/mods/",
                                      autocapitalize: "off",
                                      spellcheck: "false"
                                    }, null, 8 /* PROPS */, _hoisted_203), [
                                      [
                                        _vModelText,
                                        url,
                                        void 0,
                                        { trim: true }
                                      ]
                                    ])
                                  ]),
                                  _createElementVNode("label", null, [
                                    _createTextVNode(_toDisplayString(t("公钥指纹 · SHA-256")), 1 /* TEXT */),
                                    _withDirectives(_createElementVNode("input", {
                                      "onUpdate:modelValue": $event => ((pin) = $event),
                                      placeholder: t("64 位十六进制"),
                                      maxlength: "64",
                                      autocapitalize: "off",
                                      spellcheck: "false"
                                    }, null, 8 /* PROPS */, _hoisted_204), [
                                      [
                                        _vModelText,
                                        pin,
                                        void 0,
                                        { trim: true }
                                      ]
                                    ])
                                  ]),
                                  _createElementVNode("label", null, [
                                    _createTextVNode(_toDisplayString(t("固定清单摘要（可选）")), 1 /* TEXT */),
                                    _withDirectives(_createElementVNode("input", {
                                      "onUpdate:modelValue": $event => ((requiredHash) = $event),
                                      placeholder: t("留空则跟随签名更新"),
                                      maxlength: "64",
                                      autocapitalize: "off",
                                      spellcheck: "false"
                                    }, null, 8 /* PROPS */, _hoisted_205), [
                                      [
                                        _vModelText,
                                        requiredHash,
                                        void 0,
                                        { trim: true }
                                      ]
                                    ])
                                  ]),
                                  (url||pin||requiredHash)
                                    ? (_openBlock(), _createElementBlock("button", {
                                        key: 1,
                                        class: "link",
                                        onClick: $event => (url=pin=requiredHash='')
                                      }, _toDisplayString(t("解除绑定")), 9 /* TEXT, PROPS */, _hoisted_206))
                                    : _createCommentVNode("v-if", true),
                                  (model.platform==='ios')
                                    ? (_openBlock(), _createElementBlock("p", _hoisted_207, _toDisplayString(t("iOS 的代码模组随应用提供，联机时只下载签名数据包。")), 1 /* TEXT */))
                                    : _createCommentVNode("v-if", true)
                                ], 64 /* STABLE_FRAGMENT */))
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='journals')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 9 }, [
                      _createElementVNode("div", _hoisted_208, [
                        _createElementVNode("b", null, _toDisplayString(t("农民手册")), 1 /* TEXT */),
                        _createElementVNode("button", {
                          class: "link",
                          onClick: loadJournal,
                          disabled: loadingJournal
                        }, [
                          _createVNode(_component_glyph, { name: "refresh" }),
                          _createTextVNode(_toDisplayString(t("刷新")), 1 /* TEXT */)
                        ], 8 /* PROPS */, _hoisted_209)
                      ]),
                      loadingJournal
                        ? (_openBlock(), _createElementBlock("p", _hoisted_210, _toDisplayString(t("正在读取农民记录…")), 1 /* TEXT */))
                        : (!journal)
                          ? (_openBlock(), _createElementBlock("p", _hoisted_211, _toDisplayString(t("这里还没有农民。进入农场后，游戏会在本机留下成就记录。")), 1 /* TEXT */))
                          : _createCommentVNode("v-if", true),
                      journal
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 2 }, [
                            _withDirectives(_createElementVNode("select", {
                              class: "farmer-select",
                              "aria-label": t("选择农民"),
                              "onUpdate:modelValue": $event => ((journalIndex) = $event)
                            }, [
                              (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(journals, (r, i) => {
                                return (_openBlock(), _createElementBlock("option", {
                                  key: i,
                                  value: i
                                }, _toDisplayString(r.farm) + " · " + _toDisplayString(r.name) + " · " + _toDisplayString(t(r.mode==='dedicated'?'专用服':r.mode==='lan'?'联机':'本机')) + " · " + _toDisplayString(r.farmer.slice(-5)), 9 /* TEXT, PROPS */, _hoisted_213))
                              }), 128 /* KEYED_FRAGMENT */))
                            ], 8 /* PROPS */, _hoisted_212), [
                              [
                                _vModelSelect,
                                journalIndex,
                                void 0,
                                { number: true }
                              ]
                            ]),
                            _createElementVNode("div", _hoisted_214, [
                              _createVNode(_component_glyph, { name: "trophy" }),
                              _createElementVNode("span", null, [
                                _createElementVNode("strong", null, _toDisplayString(journal.name) + " · " + _toDisplayString(journal.farm), 1 /* TEXT */),
                                _createElementVNode("small", null, _toDisplayString(t("农民 ID")) + _toDisplayString(journal.farmer), 1 /* TEXT */)
                              ]),
                              _createElementVNode("b", null, _toDisplayString(t("已获得")) + _toDisplayString(journal.badges.length), 1 /* TEXT */)
                            ]),
                            (!journal.badges.length)
                              ? (_openBlock(), _createElementBlock("p", _hoisted_215, _toDisplayString(t("还没有解锁成就。第一次收获也值得纪念！")), 1 /* TEXT */))
                              : _createCommentVNode("v-if", true),
                            _createElementVNode("div", _hoisted_216, [
                              (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(journal.badges, (b) => {
                                return (_openBlock(), _createElementBlock("div", {
                                  class: "row",
                                  key: b.id
                                }, [
                                  _createVNode(_component_glyph, { name: "trophy" }),
                                  _createElementVNode("span", null, [
                                    _createElementVNode("strong", null, _toDisplayString(b.name), 1 /* TEXT */),
                                    _createElementVNode("small", null, _toDisplayString(b.description), 1 /* TEXT */)
                                  ])
                                ]))
                              }), 128 /* KEYED_FRAGMENT */))
                            ])
                          ], 64 /* STABLE_FRAGMENT */))
                        : _createCommentVNode("v-if", true),
                      journalSkipped
                        ? (_openBlock(), _createElementBlock("p", _hoisted_217, _toDisplayString(journalSkipped) + _toDisplayString(t("份记录无法读取，已保留原文件。")), 1 /* TEXT */))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("p", _hoisted_218, _toDisplayString(t("按农场和农民分别记录。只展示游戏中的成就，不会解锁 Steam 成就。")), 1 /* TEXT */)
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='lighting' && lightDraft)
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 10 }, [
                      _createElementVNode("div", _hoisted_219, [
                        _createVNode(_component_glyph, { name: "sun" }),
                        _createElementVNode("b", null, "SDV-Radiance " + _toDisplayString(model.lighting.version), 1 /* TEXT */),
                        _cache[5] || (_cache[5] = _createElementVNode("small", null, "phuicmt · MIT", -1 /* CACHED */))
                      ]),
                      _createElementVNode("p", _hoisted_220, _toDisplayString(t("仅在这台设备上生效。换农场或进服都会保留，朋友无需安装。")), 1 /* TEXT */),
                      (model.lighting.warning==='interrupted')
                        ? (_openBlock(), _createElementBlock("p", _hoisted_221, _toDisplayString(t("上次光影启动未完成，已恢复原版画面。可重新选择轻量模式。")), 1 /* TEXT */))
                        : (model.lighting.warning==='conflict')
                          ? (_openBlock(), _createElementBlock("p", _hoisted_222, _toDisplayString(t("这份存档已有冲突的画面模组，本次未叠加光影。")), 1 /* TEXT */))
                          : (model.lighting.warning)
                            ? (_openBlock(), _createElementBlock("p", _hoisted_223, _toDisplayString(t("光影配置或资源异常，已保留原版画面。")), 1 /* TEXT */))
                            : _createCommentVNode("v-if", true),
                      _createElementVNode("div", {
                        class: "light-modes",
                        role: "group",
                        "aria-label": t("画面光影")
                      }, [
                        (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(lightModes, ([id,label,icon]) => {
                          return (_openBlock(), _createElementBlock("button", {
                            class: "farm-card",
                            key: id,
                            "data-light": id,
                            "aria-pressed": lightDraft.mode===id,
                            onClick: $event => (lightDraft.mode=id)
                          }, [
                            _createVNode(_component_glyph, { name: icon }, null, 8 /* PROPS */, ["name"]),
                            _createElementVNode("span", null, _toDisplayString(t(label)), 1 /* TEXT */)
                          ], 8 /* PROPS */, _hoisted_225))
                        }), 128 /* KEYED_FRAGMENT */))
                      ], 8 /* PROPS */, _hoisted_224),
                      (lightDraft.mode==='custom')
                        ? (_openBlock(), _createElementBlock("div", _hoisted_226, [
                            (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(lightDials, ([key,label]) => {
                              return (_openBlock(), _createElementBlock("label", { key: key }, [
                                _createElementVNode("span", null, _toDisplayString(t(label)), 1 /* TEXT */),
                                _createElementVNode("b", null, _toDisplayString(lightDraft[key]) + "%", 1 /* TEXT */),
                                _withDirectives(_createElementVNode("input", {
                                  type: "range",
                                  min: "0",
                                  max: "100",
                                  step: "5",
                                  "onUpdate:modelValue": $event => ((lightDraft[key]) = $event),
                                  "aria-label": t(label)
                                }, null, 8 /* PROPS */, _hoisted_227), [
                                  [
                                    _vModelText,
                                    lightDraft[key],
                                    void 0,
                                    { number: true }
                                  ]
                                ])
                              ]))
                            }), 128 /* KEYED_FRAGMENT */)),
                            _createElementVNode("label", _hoisted_228, [
                              _createElementVNode("span", null, [
                                _createTextVNode(_toDisplayString(t("自动曝光")), 1 /* TEXT */),
                                _createElementVNode("small", null, _toDisplayString(t("画面忽明忽暗时请关闭")), 1 /* TEXT */)
                              ]),
                              _withDirectives(_createElementVNode("input", {
                                type: "checkbox",
                                "onUpdate:modelValue": $event => ((lightDraft.exposure) = $event)
                              }, null, 8 /* PROPS */, _hoisted_229), [
                                [_vModelCheckbox, lightDraft.exposure]
                              ])
                            ])
                          ]))
                        : (lightDraft.mode==='light')
                          ? (_openBlock(), _createElementBlock("p", _hoisted_230, _toDisplayString(t("保留水面、灯光和角色阴影。关闭雾和光束，适合手机。")), 1 /* TEXT */))
                          : (lightDraft.mode==='balanced')
                            ? (_openBlock(), _createElementBlock("p", _hoisted_231, _toDisplayString(t("启用倒影、动态阴影、雾和光束，保持像素清晰。")), 1 /* TEXT */))
                            : (lightDraft.mode==='quality')
                              ? (_openBlock(), _createElementBlock("p", _hoisted_232, _toDisplayString(t("使用完整分辨率和更细腻的阴影。发热或掉帧时请改选轻量。")), 1 /* TEXT */))
                              : (_openBlock(), _createElementBlock("p", _hoisted_233, _toDisplayString(t("不加载光影，保留上次的自定义参数。")), 1 /* TEXT */)),
                      (lightDraft.mode!=='off')
                        ? (_openBlock(), _createElementBlock("label", _hoisted_234, [
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("实验水面着色器")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t("默认使用稳定倒影。遇到彩色水面或细线请关闭。")), 1 /* TEXT */)
                            ]),
                            _withDirectives(_createElementVNode("input", {
                              type: "checkbox",
                              "onUpdate:modelValue": $event => ((lightDraft.advancedWater) = $event)
                            }, null, 8 /* PROPS */, _hoisted_235), [
                              [_vModelCheckbox, lightDraft.advancedWater]
                            ])
                          ]))
                        : _createCommentVNode("v-if", true),
                      (model.platform==='ios')
                        ? (_openBlock(), _createElementBlock("p", _hoisted_236, _toDisplayString(t("iOS 实验模式仅使用游戏绘制事件，部分效果受限。切换后需重启应用。")), 1 /* TEXT */))
                        : _createCommentVNode("v-if", true),
                      desktop
                        ? (_openBlock(), _createElementBlock("small", _hoisted_237, _toDisplayString(t("游戏中按 F7 临时开关光影，按 F6 微调。本次微调只在当前游戏中生效。")), 1 /* TEXT */))
                        : (_openBlock(), _createElementBlock("small", _hoisted_238, _toDisplayString(t("从快捷键栏按 F6 打开触屏调节，保存到本机。F7 临时开关光影。")), 1 /* TEXT */))
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='updates' && update)
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 11 }, [
                      _createElementVNode("div", _hoisted_239, [
                        _createVNode(_component_glyph, { name: canInstall?'check':'refresh' }, null, 8 /* PROPS */, ["name"]),
                        _createElementVNode("b", null, _toDisplayString(updateLabel), 1 /* TEXT */),
                        _createElementVNode("small", null, _toDisplayString(platformLabel) + " · " + _toDisplayString(clientVersion), 1 /* TEXT */)
                      ]),
                      (update.version)
                        ? (_openBlock(), _createElementBlock("div", _hoisted_240, [
                            _createElementVNode("b", null, _toDisplayString(update.version) + " · #" + _toDisplayString(update.build), 1 /* TEXT */),
                            (update.notes)
                              ? (_openBlock(), _createElementBlock("p", _hoisted_241, _toDisplayString(update.notes), 1 /* TEXT */))
                              : _createCommentVNode("v-if", true),
                            (update.state==='downloading')
                              ? (_openBlock(), _createElementBlock("div", {
                                  key: 1,
                                  class: "update-track",
                                  role: "progressbar",
                                  "aria-valuenow": Math.floor(update.bytes*100/update.size),
                                  "aria-valuemin": "0",
                                  "aria-valuemax": "100"
                                }, [
                                  _createElementVNode("span", {
                                    style: _normalizeStyle({width:(update.bytes*100/update.size)+'%'})
                                  }, null, 4 /* STYLE */)
                                ], 8 /* PROPS */, _hoisted_242))
                              : _createCommentVNode("v-if", true),
                            (update.state==='downloading')
                              ? (_openBlock(), _createElementBlock("small", _hoisted_243, _toDisplayString(amount(update.bytes)) + " / " + _toDisplayString(amount(update.size)), 1 /* TEXT */))
                              : (update.size<update.fullSize)
                                ? (_openBlock(), _createElementBlock("small", _hoisted_244, _toDisplayString(t(t('增量包'))) + " " + _toDisplayString(amount(update.size)) + " · " + _toDisplayString(t(t('完整包'))) + " " + _toDisplayString(amount(update.fullSize)), 1 /* TEXT */))
                                : (_openBlock(), _createElementBlock("small", _hoisted_245, _toDisplayString(t(t('完整包'))) + " " + _toDisplayString(amount(update.fullSize)), 1 /* TEXT */))
                          ]))
                        : _createCommentVNode("v-if", true),
                      (model.platform==='ios')
                        ? (_openBlock(), _createElementBlock("p", _hoisted_246, _toDisplayString(t("下载后导出未签名 IPA，签名时请保留应用标识。")), 1 /* TEXT */))
                        : (_openBlock(), _createElementBlock("p", _hoisted_247, _toDisplayString(t("自动下载只保存签名校验通过的更新包。退出后解压到新目录，保留原版本，存档和模组配置独立存放。")), 1 /* TEXT */)),
                      _createElementVNode("label", _hoisted_248, [
                        _createElementVNode("b", null, _toDisplayString(t("更新渠道")), 1 /* TEXT */),
                        _createElementVNode("select", {
                          value: update.options.channel,
                          disabled: update.busy||updateSending,
                          onChange: $event => (manageUpdate('settings',{channel:$event.target.value}))
                        }, [
                          _createElementVNode("option", _hoisted_250, _toDisplayString(t("预览版")), 1 /* TEXT */),
                          _createElementVNode("option", _hoisted_251, _toDisplayString(t("稳定版")), 1 /* TEXT */)
                        ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_249)
                      ]),
                      (_openBlock(true), _createElementBlock(_Fragment, null, _renderList([['autoCheck','启动时检查更新','refresh'],['autoDownload','自动下载新版本','box'],['wifiOnly','仅使用 Wi-Fi 更新','clock']], ([key,label,icon]) => {
                        return (_openBlock(), _createElementBlock("label", {
                          class: "row",
                          key: key
                        }, [
                          _createVNode(_component_glyph, { name: icon }, null, 8 /* PROPS */, ["name"]),
                          _createElementVNode("span", null, _toDisplayString(t(label)), 1 /* TEXT */),
                          _createElementVNode("input", {
                            type: "checkbox",
                            checked: update.options[key],
                            disabled: update.busy||updateSending||(key==='autoDownload'&&!update.options.autoCheck),
                            onChange: $event => (manageUpdate('settings',{[key]:$event.target.checked}))
                          }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_252)
                        ]))
                      }), 128 /* KEYED_FRAGMENT */))
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true),
                (page==='options')
                  ? (_openBlock(), _createElementBlock(_Fragment, { key: 12 }, [
                      _createElementVNode("div", _hoisted_253, [
                        _createVNode(_component_glyph, { name: "sprout" }),
                        _createElementVNode("b", null, "Stardew Unified · " + _toDisplayString(platformLabel), 1 /* TEXT */)
                      ]),
                      update
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 0,
                            class: "row",
                            "data-open-updates": "",
                            onClick: $event => (open('updates'))
                          }, [
                            _createVNode(_component_glyph, { name: "refresh" }),
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("客户端更新")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(updateLabel), 1 /* TEXT */)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_254))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("label", _hoisted_255, [
                        _createElementVNode("b", null, _toDisplayString(t("语言")), 1 /* TEXT */),
                        _createElementVNode("select", {
                          value: prefs.language,
                          "aria-label": t("语言"),
                          onChange: $event => (preference('language',$event.target.value))
                        }, [
                          _createElementVNode("option", _hoisted_257, _toDisplayString(t("简体中文")), 1 /* TEXT */),
                          _cache[6] || (_cache[6] = _createElementVNode("option", { value: "en" }, "English", -1 /* CACHED */)),
                          _createElementVNode("option", _hoisted_258, _toDisplayString(t("日本語")), 1 /* TEXT */)
                        ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_256)
                      ]),
                      _createElementVNode("label", _hoisted_259, [
                        _createElementVNode("span", null, [
                          _createElementVNode("b", null, _toDisplayString(t("启动器音乐")), 1 /* TEXT */),
                          _createElementVNode("small", null, _toDisplayString(t("果园晨光")), 1 /* TEXT */)
                        ]),
                        _createElementVNode("select", {
                          "aria-label": t("启动器音乐"),
                          value: musicLevel||'mute',
                          onChange: $event => (music($event.target.value)),
                          disabled: savingMusic
                        }, [
                          _createElementVNode("option", _hoisted_261, _toDisplayString(t("关闭")), 1 /* TEXT */),
                          (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(20, (n) => {
                            return (_openBlock(), _createElementBlock("option", {
                              value: n*5,
                              key: n
                            }, _toDisplayString(n*5) + "%", 9 /* TEXT, PROPS */, _hoisted_262))
                          }), 128 /* KEYED_FRAGMENT */))
                        ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_260)
                      ]),
                      (musicState==='unavailable')
                        ? (_openBlock(), _createElementBlock("p", _hoisted_263, _toDisplayString(t("暂时无法播放启动器音乐，游戏仍可正常启动。")), 1 /* TEXT */))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("button", {
                        class: "row",
                        onClick: $event => (open('themes'))
                      }, [
                        _createVNode(_component_glyph, { name: "sun" }),
                        _createElementVNode("span", null, _toDisplayString(t("更换主题")), 1 /* TEXT */),
                        _createVNode(_component_glyph, { name: "next" })
                      ], 8 /* PROPS */, _hoisted_264),
                      (model.lighting?.available)
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 2,
                            class: "row",
                            onClick: openLighting,
                            "data-open-lighting": ""
                          }, [
                            _createVNode(_component_glyph, { name: "sun" }),
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("画面光影")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t(lightLabel)) + " · SDV-Radiance", 1 /* TEXT */)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_265))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("button", {
                        class: "row",
                        onClick: $event => (open('players'))
                      }, [
                        _createVNode(_component_glyph, { name: "farmer" }),
                        _createElementVNode("span", null, _toDisplayString(t("本机玩家 ·")) + _toDisplayString(player.name), 1 /* TEXT */),
                        _createVNode(_component_glyph, { name: "next" })
                      ], 8 /* PROPS */, _hoisted_266),
                      settingsReady
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 3 }, [
                            _createElementVNode("div", _hoisted_267, [
                              _createElementVNode("h3", null, _toDisplayString(t("声音")), 1 /* TEXT */),
                              _createElementVNode("button", {
                                class: "link",
                                disabled: savingOption,
                                onClick: $event => (changeOption(null,''))
                              }, _toDisplayString(t("全部跟随游戏")), 9 /* TEXT, PROPS */, _hoisted_268)
                            ]),
                            _createElementVNode("p", _hoisted_269, _toDisplayString(t("只覆盖你改过的选项。进入农场时生效，选「跟随游戏」可停止覆盖。")), 1 /* TEXT */),
                            _createElementVNode("div", _hoisted_270, [
                              (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(volumes, ([key,text]) => {
                                return (_openBlock(), _createElementBlock("label", {
                                  class: "setting",
                                  key: key
                                }, [
                                  _createElementVNode("span", null, _toDisplayString(t(text)), 1 /* TEXT */),
                                  _createElementVNode("select", {
                                    "aria-label": text,
                                    disabled: savingOption,
                                    value: gameOptions[key]??'',
                                    onChange: $event => (changeOption(key,$event.target.value))
                                  }, [
                                    _createElementVNode("option", _hoisted_272, _toDisplayString(t("跟随游戏")), 1 /* TEXT */),
                                    (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(21, (n) => {
                                      return (_openBlock(), _createElementBlock("option", {
                                        key: n,
                                        value: (n-1)*5
                                      }, _toDisplayString((n-1)*5) + "%", 9 /* TEXT, PROPS */, _hoisted_273))
                                    }), 128 /* KEYED_FRAGMENT */)),
                                    (gameOptions[key]%5)
                                      ? (_openBlock(), _createElementBlock("option", {
                                          key: 0,
                                          value: gameOptions[key]
                                        }, _toDisplayString(gameOptions[key]) + "%", 9 /* TEXT, PROPS */, _hoisted_274))
                                      : _createCommentVNode("v-if", true)
                                  ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_271)
                                ]))
                              }), 128 /* KEYED_FRAGMENT */))
                            ]),
                            _createElementVNode("h3", null, _toDisplayString(t("操作与显示")), 1 /* TEXT */),
                            _createElementVNode("div", _hoisted_275, [
                              (_openBlock(true), _createElementBlock(_Fragment, null, _renderList(switches, ([key,text]) => {
                                return (_openBlock(), _createElementBlock("label", {
                                  class: "setting",
                                  key: key
                                }, [
                                  _createElementVNode("span", null, _toDisplayString(t(text)), 1 /* TEXT */),
                                  _createElementVNode("select", {
                                    "aria-label": text,
                                    disabled: savingOption,
                                    value: gameOptions[key]??'',
                                    onChange: $event => (changeOption(key,$event.target.value))
                                  }, [
                                    _createElementVNode("option", _hoisted_277, _toDisplayString(t("跟随游戏")), 1 /* TEXT */),
                                    _createElementVNode("option", _hoisted_278, _toDisplayString(t("开启")), 1 /* TEXT */),
                                    _createElementVNode("option", _hoisted_279, _toDisplayString(t("关闭")), 1 /* TEXT */)
                                  ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_276)
                                ]))
                              }), 128 /* KEYED_FRAGMENT */))
                            ])
                          ], 64 /* STABLE_FRAGMENT */))
                        : _createCommentVNode("v-if", true),
                      (model.platform==='macos')
                        ? (_openBlock(), _createElementBlock(_Fragment, { key: 4 }, [
                            _createElementVNode("h3", null, _toDisplayString(t("Mac 显示")), 1 /* TEXT */),
                            _createElementVNode("label", _hoisted_280, [
                              _createElementVNode("b", null, _toDisplayString(t("游戏分辨率")), 1 /* TEXT */),
                              _withDirectives(_createElementVNode("select", {
                                "onUpdate:modelValue": $event => ((renderer) = $event),
                                onChange: $event => (send('render:'+renderer))
                              }, [
                                _createElementVNode("option", _hoisted_282, _toDisplayString(t("跟随游戏")), 1 /* TEXT */),
                                _createElementVNode("option", _hoisted_283, _toDisplayString(t("优先 Retina")), 1 /* TEXT */),
                                _createElementVNode("option", _hoisted_284, _toDisplayString(t("兼容模式 · 标准分辨率")), 1 /* TEXT */)
                              ], 40 /* PROPS, NEED_HYDRATION */, _hoisted_281), [
                                [_vModelSelect, renderer]
                              ])
                            ]),
                            _createElementVNode("p", _hoisted_285, _toDisplayString(t("下次启动生效。画面与点击位置不一致时，选择兼容模式。按住 Control 点击可用作右键。")), 1 /* TEXT */)
                          ], 64 /* STABLE_FRAGMENT */))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("h3", null, _toDisplayString(t("启动器")), 1 /* TEXT */),
                      desktop
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 5,
                            class: "row",
                            onClick: $event => (send('locate'))
                          }, [
                            _createVNode(_component_glyph, { name: "folder" }),
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("选择游戏安装位置")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t("选择包含 StardewModdingAPI 的目录。Mac 也可以选择游戏 .app。")), 1 /* TEXT */)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_286))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("label", _hoisted_287, [
                        _createVNode(_component_glyph, { name: "sun" }),
                        _createElementVNode("span", null, _toDisplayString(t("背景动态效果")), 1 /* TEXT */),
                        _withDirectives(_createElementVNode("input", {
                          type: "checkbox",
                          "onUpdate:modelValue": $event => ((motion) = $event),
                          onChange: saveMotion
                        }, null, 40 /* PROPS, NEED_HYDRATION */, _hoisted_288), [
                          [_vModelCheckbox, motion]
                        ])
                      ]),
                      desktop
                        ? (_openBlock(), _createElementBlock("button", {
                            key: 6,
                            class: "row",
                            onClick: $event => (send('saves'))
                          }, [
                            _createVNode(_component_glyph, { name: "folder" }),
                            _createElementVNode("span", null, [
                              _createTextVNode(_toDisplayString(t("打开游戏存档目录")), 1 /* TEXT */),
                              _createElementVNode("small", null, _toDisplayString(t("导入前先备份原件，再复制整个存档文件夹")), 1 /* TEXT */)
                            ]),
                            _createVNode(_component_glyph, { name: "next" })
                          ], 8 /* PROPS */, _hoisted_289))
                        : _createCommentVNode("v-if", true),
                      _createElementVNode("h3", null, _toDisplayString(t("关于启动")), 1 /* TEXT */),
                      _createElementVNode("p", _hoisted_290, _toDisplayString(t("选择农场或房间后，启动器先核对资源和模组依赖。完成后才会打开游戏。需要单独安装 Stardew Valley 1.6.15 和 SMAPI 4.5.2。")), 1 /* TEXT */),
                      _createElementVNode("small", null, _toDisplayString(t("内部测试版")) + _toDisplayString(clientVersion) + " · " + _toDisplayString(platformLabel) + " · Stardew Valley 1.6.15", 1 /* TEXT */),
                      _createElementVNode("details", _hoisted_291, [
                        _cache[7] || (_cache[7] = _createElementVNode("summary", null, "Fusion Pixel · SIL OFL 1.1", -1 /* CACHED */)),
                        _createElementVNode("pre", null, _toDisplayString(fontLicense), 1 /* TEXT */)
                      ])
                    ], 64 /* STABLE_FRAGMENT */))
                  : _createCommentVNode("v-if", true)
              ], 512 /* NEED_PATCH */),
              (page==='mods'&&riskPending)
                ? (_openBlock(), _createElementBlock("div", _hoisted_292, [
                    _createElementVNode("strong", null, _toDisplayString(t("改变存档模组前，请先备份")), 1 /* TEXT */),
                    _createElementVNode("p", _hoisted_293, _toDisplayString(t("新增：")) + _toDisplayString(t(modChanges.added.join('、')||'无')) + _toDisplayString(t("。停用：")) + _toDisplayString(t(modChanges.removed.join('、')||'无')) + _toDisplayString(t("。换模组可能导致物品、地图或任务丢失。")), 1 /* TEXT */),
                    _createElementVNode("button", {
                      class: "wood",
                      onClick: $event => (riskPending=null)
                    }, _toDisplayString(t("返回检查")), 9 /* TEXT, PROPS */, _hoisted_294),
                    _createElementVNode("button", {
                      class: "go",
                      onClick: confirmRisk
                    }, _toDisplayString(t("我了解风险，继续校验")), 9 /* TEXT, PROPS */, _hoisted_295)
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='newfarm')
                ? (_openBlock(), _createElementBlock("div", _hoisted_296, [
                    _createElementVNode("button", {
                      class: "wood",
                      onClick: $event => (open('mods')),
                      disabled: busy
                    }, [
                      _createVNode(_component_glyph, { name: "box" }),
                      _createTextVNode(_toDisplayString(t("模组 ·")) + _toDisplayString(chosen.length), 1 /* TEXT */)
                    ], 8 /* PROPS */, _hoisted_297),
                    _createElementVNode("button", {
                      class: "go",
                      onClick: $event => (run(true)),
                      disabled: busy||!layout
                    }, [
                      _createVNode(_component_glyph, { name: "play" }),
                      _createTextVNode(_toDisplayString(t("创建角色")), 1 /* TEXT */)
                    ], 8 /* PROPS */, _hoisted_298)
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='invite')
                ? (_openBlock(), _createElementBlock("div", _hoisted_299, [
                    _createElementVNode("button", {
                      class: "wood",
                      onClick: cancelInvite
                    }, _toDisplayString(t("取消")), 9 /* TEXT, PROPS */, _hoisted_300),
                    _createElementVNode("button", {
                      class: "go",
                      onClick: $event => (run(true))
                    }, _toDisplayString(t("同步并加入")), 9 /* TEXT, PROPS */, _hoisted_301)
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='mods')
                ? (_openBlock(), _createElementBlock("div", _hoisted_302, [
                    _createElementVNode("button", {
                      class: "wood",
                      onClick: close
                    }, _toDisplayString(t("取消")), 9 /* TEXT, PROPS */, _hoisted_303),
                    _createElementVNode("button", {
                      class: "go",
                      onClick: remember,
                      disabled: busy
                    }, [
                      _createVNode(_component_glyph, { name: "check" }),
                      _createTextVNode(_toDisplayString(t("校验并保存")), 1 /* TEXT */)
                    ], 8 /* PROPS */, _hoisted_304)
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='updates'&&update)
                ? (_openBlock(), _createElementBlock("div", _hoisted_305, [
                    (update.busy)
                      ? (_openBlock(), _createElementBlock(_Fragment, { key: 0 }, [
                          (update.state!=='installing')
                            ? (_openBlock(), _createElementBlock("button", {
                                key: 0,
                                class: "wood",
                                disabled: updateSending,
                                onClick: $event => (manageUpdate('pause'))
                              }, _toDisplayString(t("暂停")), 9 /* TEXT, PROPS */, _hoisted_306))
                            : (_openBlock(), _createElementBlock("span", _hoisted_307, _toDisplayString(updateLabel), 1 /* TEXT */))
                        ], 64 /* STABLE_FRAGMENT */))
                      : (_openBlock(), _createElementBlock(_Fragment, { key: 1 }, [
                          (update.version&&!['skipped','exported'].includes(update.state))
                            ? (_openBlock(), _createElementBlock("button", {
                                key: 0,
                                class: "wood",
                                disabled: updateSending,
                                onClick: $event => (manageUpdate('skip'))
                              }, _toDisplayString(t("跳过此版")), 9 /* TEXT, PROPS */, _hoisted_308))
                            : _createCommentVNode("v-if", true),
                          canInstall
                            ? (_openBlock(), _createElementBlock("button", {
                                key: 1,
                                class: "go",
                                disabled: updateSending,
                                onClick: $event => (manageUpdate('install'))
                              }, _toDisplayString(t(model.platform==='ios'?t('导出 IPA'):t('显示更新包'))), 9 /* TEXT, PROPS */, _hoisted_309))
                            : (['available','paused','network','failed','wifi'].includes(update.state))
                              ? (_openBlock(), _createElementBlock("button", {
                                  key: 2,
                                  class: "go",
                                  disabled: updateSending,
                                  onClick: $event => (manageUpdate('download'))
                                }, _toDisplayString(t(update.bytes?t('继续下载'):t('下载更新'))), 9 /* TEXT, PROPS */, _hoisted_310))
                              : (_openBlock(), _createElementBlock("button", {
                                  key: 3,
                                  class: "go",
                                  disabled: updateSending,
                                  onClick: $event => (manageUpdate('check'))
                                }, [
                                  _createVNode(_component_glyph, { name: "refresh" }),
                                  _createTextVNode(_toDisplayString(t("检查更新")), 1 /* TEXT */)
                                ], 8 /* PROPS */, _hoisted_311))
                        ], 64 /* STABLE_FRAGMENT */))
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='lighting')
                ? (_openBlock(), _createElementBlock("div", _hoisted_312, [
                    _createElementVNode("button", {
                      class: "wood",
                      disabled: savingLight,
                      onClick: $event => (saveLighting(true))
                    }, _toDisplayString(t("关闭光影")), 9 /* TEXT, PROPS */, _hoisted_313),
                    _createElementVNode("button", {
                      class: "go",
                      disabled: savingLight,
                      onClick: $event => (saveLighting())
                    }, [
                      _createVNode(_component_glyph, { name: "check" }),
                      _createTextVNode(_toDisplayString(t("保存设置")), 1 /* TEXT */)
                    ], 8 /* PROPS */, _hoisted_314)
                  ]))
                : _createCommentVNode("v-if", true),
              (page==='dedicated')
                ? (_openBlock(), _createElementBlock("div", _hoisted_315, [
                    _createElementVNode("button", {
                      class: "wood",
                      onClick: close
                    }, _toDisplayString(t("取消")), 9 /* TEXT, PROPS */, _hoisted_316),
                    _createElementVNode("button", {
                      class: "go",
                      onClick: connectDedicated,
                      disabled: busy
                    }, [
                      _createVNode(_component_glyph, { name: "check" }),
                      _createTextVNode(_toDisplayString(t("同步并加入")), 1 /* TEXT */)
                    ], 8 /* PROPS */, _hoisted_317)
                  ]))
                : _createCommentVNode("v-if", true)
            ], 10 /* CLASS, PROPS */, _hoisted_26)
          ], 8 /* PROPS */, _hoisted_25))
        : _createCommentVNode("v-if", true),
      busy
        ? (_openBlock(), _createElementBlock("div", _hoisted_318, [
            _createElementVNode("section", _hoisted_319, [
              _createVNode(_component_glyph, { name: "sprout" }),
              _createElementVNode("div", _hoisted_320, [
                _createElementVNode("strong", null, _toDisplayString(t(progress)), 1 /* TEXT */),
                _cache[8] || (_cache[8] = _createElementVNode("div", {
                  class: "track",
                  "aria-hidden": "true"
                }, null, -1 /* CACHED */)),
                _createElementVNode("small", null, _toDisplayString(t(page==='dedicated' ? '多人农场' : displayTarget)), 1 /* TEXT */)
              ])
            ])
          ]))
        : _createCommentVNode("v-if", true),
      notice
        ? (_openBlock(), _createElementBlock("div", {
            key: 2,
            class: "toast",
            role: "alert",
            onClick: $event => (notice='')
          }, _toDisplayString(t(notice)), 9 /* TEXT, PROPS */, _hoisted_321))
        : _createCommentVNode("v-if", true)
    ], 10 /* CLASS, PROPS */, _hoisted_1))
  }
}
})();
