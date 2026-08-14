# התחלה מהירה — Cars Project

מסמך זה הוא **המדריך הרשמי** מרגע שפותחים את תיקיית הפרויקט.  
עקוב אחריו בסדר — אל תדלג שלבים.

---

## 0. מה זה הפרויקט?

משחק מרוצים מקוון — **מיומנות בלבד מנצחת**, קוסמטיקה בלבד (בלי pay-to-win).  
שלב נוכחי: **פרוטוטייפ נהיגה** — מסלול בדיקה אחד, תחושת נהיגה, ייצוא לטלפון.

**מקור אמת לעיצוב:** `docs/research.md` + `docs/design-feel.md`  
**מקור אמת למסלול (שלב 0):** `.cursor/skills/track-generation/SKILL.md`  
**איגוד מוצר + פקודות חוזרות:** [`docs/PLAYBOOK-FINAL-PRODUCT-he.md`](PLAYBOOK-FINAL-PRODUCT-he.md)

---

## 1. פתיחת הפרויקט ב-Unity (פעם ראשונה)

### דרישות
- **Unity Hub** מותקן
- **Unity 6** (בפרויקט: 6000.x — ראה `ProjectSettings/ProjectVersion.txt`)

### צעדים
1. פתח **Unity Hub**
2. **Add → Add project from disk**
3. בחר את התיקייה:  
   `C:\Users\Boaz\cars project`  
   (שורש ה-repo — **לא** תת-תיקיית `unity-client`)
4. המתן לייבוא ראשון (5–15 דקות בפעם הראשונה — Unity בונה את `Library/`)
5. אם מופיעה הודעה על **Input System** — אשר והפעל מחדש את העורך

### MCP Unity (אופציונלי — לעבודה עם Cursor)
1. ב-Unity: **Tools → MCP Unity → Server Window**
2. לחץ **Start Server** (פורט 8090)
3. ב-Cursor: ודא ש-MCP מחובר לפני שמבקשים מהסוכן לבנות סצנה

---

## 2. סדר עבודה יומיומי (5 דקות עד Play)

> **חשוב:** אל תבנה מסלול בזמן **Play Mode**. תמיד **Stop** לפני בנייה.

### שלב א — הכנה
| # | פעולה |
|---|--------|
| 1 | פתח סצנה `Assets/_Project/Scenes/Prototype.unity` |
| 2 | ודא שאתה **לא** ב-Play (כפתור Stop אפור) |
| 3 | חכה שסיום קומפילציה (גלגל בפינה ימנית-תחתונה) |

### שלב ב — בנייה אוטומטית (מומלץ)
**Tools → Racing Project → 00 · Quick Play Setup (All-in-One)**

זה מריץ ברצף:
- מחיקת מסלולים ישנים + בניית מסלול בדיקה נקי
- זרימת משחק (תפריט + מוסך)
- Driving Feel Designer
- תיקון נהיגה + מצלמה + HUD

### שלב ג — שמירה
**Ctrl+S** (שמור את הסצנה)

### שלב ד — נסיעה
לחץ **Play**

### בדיקה שהמסלול תקין
ב-**Hierarchy** תחת `Track_DriftTest` אמור להיות בערך:
```
Track_DriftTest
├── Road          ← mesh אחד
├── Grass         ← mesh אחד
├── CenterLine
├── DriftGround
├── Checkpoints
└── StartBanner
```

ב-**Console** אחרי בנייה:
```
[TRACK] Built '...' — PASS — asphalt ...
[BOOT] Quick Play Setup complete
```

**אם אין PASS** — אל תמשיך ל-Play. שלח צילום Console.

---

## 3. תפריטים — מה להשתמש ומה להימנע

### השתמש (שלב נוכחי)
| תפריט | מתי |
|--------|-----|
| **00 · Quick Play Setup** | כל פעם שמשהו מבולגן / התחלה נקייה |
| **09 · Build Driving Feel Test Circuit** | רק מסלול (בלי שאר ההגדרות) |
| **05 · Track Planner Window** | שינוי גודל אובל + Validate + Build |
| **20 · Repair Drive Setup** | רכב לא נוסע / מצלמה שבורה |
| **50 · Build Android APK** | ייצוא לטלפון |

### הימנע עכשיו (legacy / ניסויים — יוצרים בלאגן)
| תפריט | למה |
|--------|-----|
| **07 · Modular Toy Track** | פלאחים — לא מיושר לשלב 0 |
| **06 · Hex Summit** | מסלול מורכב ישן |
| **10 · Forest Skill Circuit** | אלפי קטעים — שביר ויזואלית |
| **40–41 · Casual Kart / Forest** | ניסויים |
| **99 · Flat Stadium Legacy** | קוד ישן |

---

## 4. מסלול — הלוגיקה בקצרה

```
PlanarTrackLoop.BuildRoundedStadium   →  לולאה סגורה פשוטה (אובל)
        ↓
FlatLoopTrackMesh.BuildPoints         →  טבעת נקודות + Right + Tangent
        ↓
RecenterPoints + root ב-offset        →  קואורדינטות מקומיות נקיות
        ↓
CleanStadiumTrackKit                  →  Road אחד + Grass אחד (רציפים)
        ↓
TrackDrivabilityValidator             →  PASS לפני שמירה
```

**חוק זהב:** אותה טבעת `Point[]`, `closed=true`, **mesh אחד לכביש**, **mesh אחד לדשא**.  
לא `Seg_0`, `Seg_1`… לא שכבות על שכבות.

---

## 5. בעיות נפוצות

| תסמין | פתרון |
|--------|--------|
| רכב משתולל / מתהפך | **Stop** → **00** או **20 Repair Drive** — טיונינג ~150 קמ"ש + קוליידר כביש בלבד |
| מסלול מפורק / משולשים (כמו בתמונה) | **Stop** → חכה קומפילציה → **00 Quick Play Setup** → **Ctrl+S**. אם עדיין שבור — בדוק Console ל-`max center step` |
| `[BOOT] Track failed drivability` | **Stop** → חכה קומפילציה → **09** או **00** שוב |
| רכב באוויר / 0/4 גלגלים | **20 Repair Drive Setup** או **00** מחדש |
| MCP לא מגיב | **Stop Play** → Start Server ב-MCP Unity |
| Console מלא שגיאות אדומות | צא מ-Play, המתן קומפילציה, הרץ **00** |

---

## 6. ייצוא לטלפון (Android)

1. **File → Build Settings** — ודא שסצנות Boot/Menu/Garage/Prototype מסומנות
2. **Tools → Racing Project → 50 · Build Android APK (Phone Test)**
3. קובץ APK ייווצר בנתיב שמופיע ב-Console
4. העבר לטלפון והתקן (Developer mode + USB או שליחת קובץ)

---

## 7. עבודה עם Cursor / סוכן AI

כשפותחים שיחה חדשה על מסלול, כתוב במפורש:

> "שלב 0 בלבד — אובל שטוח, DrivingTestTrackBuilder + CleanStadiumTrackKit.  
> אל תשתמש ב-Modular, Forest, LoopTrackDressingBuilder."

סוכן חייב לקרוא:
- `.cursor/skills/track-generation/SKILL.md`
- `docs/START-HERE-he.md` (מסמך זה)

---

## 8. מבנה תיקיות חשוב

| נתיב | תוכן |
|------|--------|
| `Assets/_Project/Scenes/` | סצנות המשחק |
| `Assets/_Project/Scripts/Track/` | לוגיקת מסלול (runtime) |
| `Assets/_Project/Scripts/Editor/` | בנאי מסלול (Editor בלבד) |
| `docs/` | תיעוד |
| `.cursor/rules/` | חוקים לסוכנים |
| `.cursor/skills/` | מיומנויות (track-generation וכו') |

---

## 9. צ'קליסט לפני "סיימתי להיום"

- [ ] **00** רץ בלי שגיאה אדומה ב-Console
- [ ] `[TRACK] ... PASS` מופיע
- [ ] **Ctrl+S** על Prototype
- [ ] **Play** — רכב על כביש, 4/4 גלגלים
- [ ] (אופציונלי) APK נבנה בהצלחה

---

## 10. מה הלאה (רק אחרי ששלב 0 יציב)

1. פס אדום-לבן רציף (לא Seg_i)
2. גדר פשוטה מחוץ לדשא
3. פלאחים מודולריים (Blender + `docs/modular-track-pieces.md`)
4. גבעות / סללום (עם Validate מחדש)
5. רשת / Fusion 2 (`docs/roadmap.md`)

**אל תדלג לשלבים 3–4 לפני שיש PASS + נסיעה חלקה.**

---

*עודכן: יולי 2026 — מסלול: CleanStadiumTrackKit + DrivingTestTrackBuilder*
