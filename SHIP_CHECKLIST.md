# SHIP_CHECKLIST.md — Playtesting, QA & Release Law

**The last-mile bible: how builds get tested, what must be true before players
see them, and the compliance work the monetization plan makes mandatory.
Boring on purpose — this is the doc that prevents the 1-star launch.**

> **For Claude Code:** Consult before any external build (testers, soft launch,
> store submission). §1–2 run every build; §3–4 run before store releases.

---

## 1. PLAYTEST PROTOCOL (feel is tested on humans, data on bots)

- **Weekly feel test (internal):** drive the current build 15 min on the target
  mid-range phone (never only in-editor). Run TEST_LAB workflows for anything
  changed. Log feel notes next to sweep tables.
- **The 5-human test (per GAME_SPEC milestone):** 5 outsiders, no coaching, watch
  silently — note where they hesitate, what they never find, when they stop.
  Success signal = voluntary restarts (V0 criterion: ≥4/5). Fix the top 3
  observed frictions before the next round; re-test with fresh humans.
- **FTUE audit each phase:** screen-record a first-ever session; every tap
  before the first race must justify itself (target <10s to racing, GAME_SPEC).
- Feedback intake: Discord bug/feel channels (MARKETING_OPS §2.1) triaged weekly
  into GAME_SPEC backlog notes.

## 2. BUILD QA GATE (every build that leaves the dev machine)

- **Device matrix ⚙:** 1 low-end Android (3GB RAM) · 1 mid Android (the 60fps
  reference device, TEST_LAB §6) · 1 recent Android · 1 older iPhone · 1 recent
  iPhone. All: install → FTUE → 3 races → garage → resume-from-background.
- TEST_LAB perf lap green on heaviest track; no GC spikes; battery/thermal spot
  check (15 min race session).
- Interrupt matrix: incoming call mid-race · audio focus loss (music app) ·
  rotation/notch/safe-area · offline mode (time trial must work fully offline;
  online features fail soft with in-voice copy, STORY_WORLD §2).
- Crash reporting + analytics events (MARKETING_OPS §3) verified firing in the
  build; version code bumped; release notes drafted in-voice.
- All checklists of touched domains run (the CLAUDE.md table decides which).

## 3. COMPLIANCE (triggered by ads + accounts + minors playing racers)

- **Privacy:** privacy policy URL (generated, reviewed) · data collection matches
  the policy · account deletion path (store requirement) · data-safety forms
  (Play) / privacy nutrition labels (App Store) accurate.
- **Consent:** ad-consent flow (GDPR: UMP or equivalent; ATT prompt on iOS) shown
  BEFORE any ad SDK initializes · COPPA posture: not directed at children, no
  behavioral ads for under-consent users; age-appropriate store rating
  (racing/no violence → E/3+ likely, verify via IARC questionnaire).
- **Monetization compliance:** purchases restorable · prices localized by store ·
  no misleading offers (GAME_DESIGN law already forbids) · rewarded ads clearly
  labeled as ads.
- **Licenses:** CREDITS.md complete (every external/AI asset with source +
  license, ART_DIRECTION §7) · font licenses · ad SDK / middleware licenses ·
  screen it before every store release.
- **Business ⚙:** developer accounts (Play $25 once, Apple $99/yr) under a real
  entity when revenue starts; tax/banking forms before first payout.

## 4. RELEASE RITUAL

1. Freeze: no feature merges; QA gate (§2) on release candidate.
2. Store pack: screenshots/video per MARKETING_OPS §2.2 (current build, real
   gameplay), description in-voice, keywords set, what's-new written.
3. Staged rollout: 10% → monitor crash rate (<1%) & D1 for 48h → 50% → 100%.
4. Rollback plan: previous build kept publishable; server flags can disable
   tournaments/ads independently of a binary push.
5. Post-release watch (first 72h): crashes, store reviews (reply in-voice),
   gate metrics vs MARKETING_OPS §3, hotfix threshold: any crash >0.5% of
   sessions or progress-blocking bug ships a fix within 48h.
6. Retro: what leaked through QA → new §2 line item. This checklist grows the
   same way LLM_3D_DIRECTOR §8 does — never the same leak twice.

**CLAUDE.md row:**
`| SHIP_CHECKLIST.md | How builds reach players: playtest protocol, QA gate, device matrix, privacy/ads compliance, release ritual | any external build, store submission, ad/analytics SDK work, release or hotfix |`
