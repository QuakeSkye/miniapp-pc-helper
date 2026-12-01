// Shared with the native launch gate; never allow arbitrary AppIDs.
import targets from './hema-targets.json' with { type: 'json' };
export const TARGETS = Object.freeze(targets);
export const TARGET_STRATEGIES = Object.freeze({
  wx26a31270d9ab25e0: 'hema',
  wx28be50015b0f8a29: 'hema',
  wxb344a8513eaaf849: 'sams',
});
export const isSupportedApp = appid => Object.hasOwn(TARGETS, appid);
export const getTargetStrategy = appid => (Object.hasOwn(TARGET_STRATEGIES, appid) ? TARGET_STRATEGIES[appid] : null);
