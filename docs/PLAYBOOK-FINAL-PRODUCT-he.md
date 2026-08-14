# מדריך הפעלה — איגוד המוצר הסופי

מסמך זה מאגד את **רוב הבקשות המרכזיות** מהשיחה בין המפתח לסוכן, ומספק **פקודות חוזרות** לבנייה, בדיקה, אריזה וארגון מחדש של הפרויקט.

**קשור:** [`START-HERE-he.md`](START-HERE-he.md) (התחלה יומיומית) · [`research.md`](research.md) (ארכיטקטורה) · [`.cursor/skills/track-generation/SKILL.md`](../.cursor/skills/track-generation/SKILL.md)

---

## 1. מה ביקשנו להשיג (סיכום השיחה)

| # | בקשה | סטטוס |
|---|------|--------|
| 1 | מסלול מרוצים **סגור, נסיע**, בלי משולשים / שכבות שבורות | ✅ אובל שטוח — `DrivingTestTrackBuilder` |
| 2 | **מקור אמת אחד** — לא 8 בנאים במקביל | ⚠️ חלקי — יש רשימת "אל תשתמש" + skill |
| 3 | ולידציה לפני שמירה (`PASS` ב-Console) | ✅ `TrackDrivabilityValidator` |
| 4 | מסמך התחלה מפורש מפתיחת התיקייה | ✅ `START-HERE-he.md` |
| 5 | **ZIP** לייצוא הפרויקט | ✅ (ראה סעיף 7) |
| 6 | תיקון גיאומטריית אובל (קפיצות בין קטעים) | ✅ `PlanarTrackLoop.BuildRoundedStadium` |
| 7 | רכב **יציב** — לא משתולל / מתהפך | ✅ קוליידר כביש בלבד + טיונינג ~150 קמ"ש |
| 8 | קוליידרים **תמיד** על הכביש בלבד | ✅ `TrackRoadColliderBaker` |
| 9 | אתגרים במסלול (פניות, גבעות, מודולרי) | 🔜 אחרי שלב 0 יציב |
| 10 | ארגון מוצר סופי לחזרה חוזרת | 📄 מסמך זה |

---

## 2. עקרונות מוצר (לא לסטות)

1. **מיומנות בלבד** — בלי pay-to-win (קוסמטיקה בלבד).
2. **שרת סמכותי** — הלקוח לא מחליט זמן הקפה / מהירות (יעד עתידי).
3. **מסלול שלב 0:** אובל שטוח אחד → `Road` + `Grass` + `CenterLine` (mesh רציף).
4. **קוליידר אחד לכביש** — דשא ויזואלי בלבד.
5. **נהיגה בדיקה:** ~150 קמ"ש על מסלול drift (לא 300 קמ"ש של יער).
6. **בנייה רק ב-Editor** — תמיד **Stop** לפני תפריטי בנייה.

---

## 3. מפת שלבים — מה עושים ובאיזה סדר

```
שלב 0  אובל שטוח + רכב יציב + Quick Play     ← אתם כאן
שלב 1  פס אדום-לבן רציף + גדר חיצונית
שלב 2  מודולרי (Blender panels) + metadata
שלב 3  גבעות / סללום + Validate מחדש
שלב 4  רשת multiplayer (Fusion 2) + anti-cheat
שלב 5  LiveOps / קוסמטיקה / APK production
```

**כלל:** לא עוברים לשלב N+1 לפני שיש `[TRACK] PASS` + Play חלק + Ctrl+S.

---

## 4. פקודות Unity — תפריט `Tools → Racing Project`

### 4.1 תסריט יומי (חובה)

| סדר | פעולה | מתי |
|-----|--------|-----|
| 1 | פתח `Assets/_Project/Scenes/Prototype.unity` | תמיד |
| 2 | **Stop** (לא ב-Play) | לפני כל בנייה |
| 3 | **`00 · Quick Play Setup (All-in-One)`** | התחלה נקייה / בלאגן |
| 4 | **Ctrl+S** | אחרי כל בנייה מוצלחת |
| 5 | **Play** | בדיקה |

### 4.2 תפריטים מותרים (שלב 0)

| תפריט | תפקיד |
|--------|--------|
| **00 · Quick Play Setup** | הכל ביחד: מסלול + flow + נהיגה + מצלמה |
| **09 · Build Driving Feel Test Circuit** | רק מסלול (בלי שאר ההגדרות) |
| **05 · Track Planner Window** | שינוי מידות אובל → Validate → Build |
| **20 · Repair Drive Setup** | רכב משתולל / מצלמה / קוליידרים / spawn |
| **11 · Setup Driving Feel Designer** | כלי טלמטריה F3/F4 |
| **01 · Build Game Flow** | Boot / Menu / Garage |
| **50 · Build Android APK** | ייצוא לטלפון |
| **00 · Auto Setup When Opening Prototype** | אופציונלי — הרצה אוטומטית פעם ב-session |

### 4.3 תפריטים אסורים (יוצרים בלאגן)

| תפריט | סיבה |
|--------|------|
| **07 · Modular Toy Track** | פלאחים ניסיוניים |
| **06 · Hex Summit** | מסלול ישן |
| **10 · Forest Skill Circuit** | אלפי `Seg_i` |
| **40 / 41 · Casual Kart / Forest** | ניסויים |
| **99 · Flat Stadium Legacy** | קוד legacy |
| **08 · Bake Manual Piece Layout** | לפני שלב 2 |

---

## 5. מה לחפש ב-Console (אימות הצלחה)

### מסלול תקין
```
[TRACK] Built 'stadium-custom' — lap ~XXXXm. PASS — asphalt ...
[BOOT] Quick Play Setup complete — Drift Test Circuit, closed mesh loop. Press Play.
[DRIVE] Driving-feel handling — ~150 km/h cap, stable on flat stadium.
```

### כישלון — עצור ואל תלחץ Play
```
[TRACK] DRIVABILITY FAIL — ...
[BOOT] Quick Play Setup failed: Track failed drivability check.
max center step XXm (limit 20m)
```

**פעולה:** Stop → המתן קומפילציה → **00** שוב → אם נכשל → **09** → **20**.

---

## 6. Hierarchy תקין אחרי בנייה

```
Track_DriftTest
├── Road              ← MeshCollider (אספלט בלבד)
├── Grass             ← ללא Collider (ויזואלי)
├── CenterLine
├── DriftGround       ← ללא Collider
├── Checkpoints
│   └── Checkpoint_0_Finish
└── StartBanner
```

**אסור לראות:** `Seg_0`, `Seg_1`, `Track_ForestSkill` פעיל, שני `BotCar`.

---

## 7. פקודות אריזה (ZIP) — PowerShell

הרץ **מחוץ ל-Unity** (סגור Unity אם רוצים לכלול `Temp/`).

### ZIP קל (~7 MB) — בלי Library
מתאים לשליחה / גיבוי קוד. Unity ייבא מחדש בפתיחה ראשונה.

```powershell
$zipPath = "C:\Users\Boaz\cars-project-export.zip"
$root = "C:\Users\Boaz\cars project"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Push-Location $root
tar -acf $zipPath --exclude=Library --exclude=Temp --exclude=Logs --exclude=.vs --exclude=obj `
  Assets docs .cursor Packages ProjectSettings Tools tools-blender `
  backend-nakama game-server infra liveops README.md .gitignore .cursorrules
Pop-Location
```

### ZIP מלא + לוגים (~1 GB) — עם Library
פתיחה מהירה באותה מכונה / גיבוי מלא.

```powershell
$zipPath = "C:\Users\Boaz\cars-project-full-with-logs.zip"
$root = "C:\Users\Boaz\cars project"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Push-Location $root
tar -acf $zipPath --exclude=.vs --exclude=obj --exclude=Temp `
  Assets docs .cursor Packages ProjectSettings Tools tools-blender `
  backend-nakama game-server infra liveops Logs Library `
  README.md .gitignore .cursorrules *.csproj *.sln
Pop-Location
```

**מיקומים שנוצרו בשיחה:**
- `C:\Users\Boaz\cars-project-export.zip`
- `C:\Users\Boaz\cars-project-full-with-logs.zip`

---

## 8. תסריט "איגוד מוצר מחדש" (מאפס עד Play)

העתק ועקוב בסדר — זה **המסלול המלא** לארגון מחדש של גרסה עובדת:

### שלב A — סביבה
- [ ] Unity Hub → פרויקט: `C:\Users\Boaz\cars project`
- [ ] סצנה: `Prototype.unity`
- [ ] **Stop** + המתן קומפילציה

### שלב B — בנייה
- [ ] `Tools → Racing Project → 00 · Quick Play Setup`
- [ ] Console: `[TRACK] ... PASS`
- [ ] Console: `[BOOT] Quick Play Setup complete`
- [ ] **Ctrl+S**

### שלב C — בדיקת Play
- [ ] Play → רכב על כביש
- [ ] 4/4 גלגלים (F3 טלמטריה)
- [ ] נסיעה יציבה ~30 שניות בלי reset loop
- [ ] **Stop**

### שלב D — אם הרכב משתולל
- [ ] `20 · Repair Drive Setup`
- [ ] **Ctrl+S** → Play שוב

### שלב E — ייצוא (אופציונלי)
- [ ] `50 · Build Android APK` או ZIP מסעיף 7

### שלב F — גיבוי
- [ ] הרץ ZIP מלא + לוגים
- [ ] שמור צילום Hierarchy + Console עם PASS

---

## 9. פקודות לסוכן Cursor (הדבק בשיחה חדשה)

### מסלול בלבד
```
שלב 0 בלבד — אובל שטוח.
השתמש ב-DrivingTestTrackBuilder + CleanStadiumTrackKit + TrackRoadColliderBaker.
קרא: .cursor/skills/track-generation/SKILL.md ו-docs/PLAYBOOK-FINAL-PRODUCT-he.md
אל תשתמש ב-Modular, Forest, LoopTrackDressingBuilder, LegacyFlatStadium.
```

### רכב / פיזיקה
```
תקן נהיגה על Track_DriftTest בלבד.
DrivingFeelControlApplier (~150 קמ"ש), קוליידר רק על Road, PurgeExtraBotCars.
אל תחיל RealisticControlApplier 300 קמ"ש על מסלול drift.
```

### ארגון / ניקוי legacy
```
העבר בנאי מסלול ישנים ל-Editor/Track/_Legacy/, הסר מהתפריט,
צור docs/track-scene-contract.md — מקור אמת יחיד למסלול.
```

---

## 10. קבצי מקור אמת (איפה הקוד החי)

| נושא | קובץ |
|------|------|
| בנאי מסלול ראשי | `Assets/_Project/Scripts/Editor/DrivingTestTrackBuilder.cs` |
| mesh כביש+דשא | `Assets/_Project/Scripts/Editor/CleanStadiumTrackKit.cs` |
| קוליידר כביש | `Assets/_Project/Scripts/Editor/TrackRoadColliderBaker.cs` |
| גיאומטריית אובל | `Assets/_Project/Scripts/Track/PlanarTrackLoop.cs` |
| ולידציה | `Assets/_Project/Scripts/Track/TrackDrivabilityValidator.cs` |
| Quick Play | `Assets/_Project/Scripts/Editor/PlayableBootstrap.cs` |
| טיונינג נהיגה drift | `Assets/_Project/Scripts/Editor/DrivingFeelControlApplier.cs` |
| תיקון נהיגה | `Assets/_Project/Scripts/Editor/DriveSetupRepairer.cs` |
| רכב | `Assets/_Project/Scripts/Vehicle/VehicleController.cs` |
| מדריך התחלה | `docs/START-HERE-he.md` |
| חוקי מסלול לסוכן | `.cursor/skills/track-generation/SKILL.md` |

### קבצים שלא לגעת בהם למסלול שלב 0
- `LoopTrackDressingBuilder.cs` (Seg_i)
- `ModularLoopTrackBuilder.cs`
- `ForestSkillCircuitBuilder.cs` (יער / מורכב)

---

## 11. טבלת תקלות → פקודה

| תסמין | פקודה |
|--------|--------|
| מסלול משולש / T-junction | **00** אחרי קומפילציה |
| `DRIVABILITY FAIL` | **09** או **00** |
| רכב משתולל / מתהפך | **20** או **00** |
| 0/4 גלגלים | **20** |
| MCP לא עובד | Stop Play → MCP Start Server |
| Console אדום אחרי Play | Stop → **00** |
| שחזור טיונינג 150 קמ"ש | **90 Advanced → Restore Handling Checkpoint** (יער) — על drift השתמש ב-**20** |

---

## 12. צ'קליסט "מוצר מוכן לשלב הבא"

מסמן ✅ רק כשהכל מתקיים:

- [ ] `[TRACK] PASS` ב-Console
- [ ] `[BOOT] Quick Play Setup complete`
- [ ] Hierarchy נקי (סעיף 6)
- [ ] Play 60 שניות — ללא reset אוטומטי
- [ ] Ctrl+S על Prototype
- [ ] ZIP גיבוי נוצר (סעיף 7)
- [ ] `START-HERE-he.md` מעודכן אם השתנה workflow

---

## 13. מה הלאה (בקשות עתידיות מהשיחה)

1. **פס אדום-לבן רציף** — strip אחד, לא `Seg_i`
2. **גדר / עמודי תאורה** מחוץ לדשא
3. **אתגרים:** פניות חדות, גבעה קלה, סללום (Track Planner + Validate)
4. **איחוד בנאים** ל-`_Legacy/` + תפריט יחיד
5. **מסמך** `docs/track-scene-contract.md`
6. **רשת / Fusion 2** לפי `docs/roadmap.md`

---

*נוצר: יולי 2026 — מאגד שיחת פיתוח מסלול + נהיגה + ייצוא*
