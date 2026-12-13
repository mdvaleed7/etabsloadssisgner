# Decisions | 2026-12-13

Smoke tests link the actual Models.cs and Is875WindCalculator.cs so pure checks need no CSI installation. The root project accepts an explicit EtabsApiPath before local References and its ETABS 22 fallback; the standalone wind project still targets 23. No default host version changed.
