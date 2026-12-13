# Decisions | 2026-12-13

Smoke tests link the actual Models.cs and Is875WindCalculator.cs so pure checks need no CSI installation. The root project accepts an explicit EtabsApiPath before local References and its ETABS 22 fallback; the standalone wind project still targets 23. No default host version changed.

[CSI SetSlab](https://docs.csiamerica.com/help-files/etabs-api-2016/html/5dc4e0d8-87be-b466-fd29-ac59f5b2bffe.htm) can modify existing properties. Allocate a fresh name from the current all-area list; never adopt pre-existing definitions by name. Only reuse the exact material and thickness within this batch, with readback before assignment. Require verified concrete, not a guessed grade. Length extraction and writeback share the same display unit factors. A failed assignment may leave an unused section; do not delete automatically.
