# מסלול מודולרי — פלאחים כמו מסלול צעצוע

## מה הבנתי שאתה רוצה

1. **פלאחים (tiles)** עם סוגים ברורים: ישר, עקומה קלה, פנייה 90°, ועלייה/ירידה בגובה.
2. **חיבור כמו פאזל** — EXIT של פלאח אחד נצמד ל-ENTRY של הבא (בלי חפיפה, בלי “פלחים על פלחים”).
3. **שלד אחד** — כל הפלאחים ממזגים קו מרכז אחד; ממנו נבנים mesh + קוליידר רציפים.
4. **ברירת מחדל** — שול shoulder ליד האספלט + פס אדום-לבן + גדר, כמו בבניות הקודמות.
5. **גובה כחלק מהמסלול** — עליות/ירידות בקו המרכז, לא משטחים שחפים אחד על השני.

---

## סוגי הפלאחים (קטלוג)

| ID | סוג | תיאור |
|----|-----|--------|
| `S40`, `S60`, `S80` | ישר | שטוח |
| `H40_Up8`, `H40_Up12`, `H40_Down8`… | גבעה | ישר עם שינוי גובה מובנה |
| `G45_R/L`, `G60_R/L`, `G90_R/L` | עקומה קלה | 45° / 60° / 90° רדיוס רחב |
| `T90_R/L` | שיעול 90° | רדיוס צר (28 m) |

**ENTRY** של כל פלאח: מקור מקומי `(0,0,0)`, כיוון `+Z`.  
**EXIT**: נקודה וכיוון מחושבים אנליטית — כך הלולאה נסגרת בלי פערים.

קוד: `Assets/_Project/Scripts/Track/TrackPieceCatalog.cs`

---

## בנייה אוטומטית ב-Unity

1. צא מ-Play Mode.
2. **Tools → Racing Project → 07 · Build Modular Toy Track (Panels)**  
   (או **00 · One Test Track Only** — אותו בנאי).
3. שמור סצנה (`Ctrl+S`) ו-Play.

תחת `Track_DriftTest/TrackPieceLayout` תראה “רפאים” של כל פלאח — לדיבוג ולעריכה ידנית.

מתכון ברירת מחדל: משושה עם עליות (`TrackPieceCatalog.SummitToyLoopRecipe`).

---

## בנייה ידנית בסצנה

### שלב 1 — הוסף פלאחים

1. צור Empty: `Piece_00`.
2. הוסף `TrackPieceMarker`, שדה **Piece Id** = למשל `S60`.
3. שכפל והזז כך ש-**מיקום + סיבוב** של הפלאח הבא = נקודת ה-EXIT הצהובה (Gizmo כשהאובייקט נבחר).

### שלב 2 — בדוק ב-Gizmo

- כדור **ירוק** = ENTRY  
- כדור **צהוב** + חץ = EXIT  
- קו תכלת = קו מרכז הפלאח

### שלב 3 — אפה

**Tools → Racing Project → 08 · Bake Manual Piece Layout**

המערכת מסדרת שרשרת לפי מרחק EXIT→ENTRY ומייצרת mesh אחד.

### טיפים

- סדר הפלאחים חייב להיות שרשרת אחת (בלי ענפים).
- לולאה סגורה: EXIT האחרון קרוב ל-ENTRY הראשון (< 2.5 m).
- לשנות מתכון בקוד: מערך מחרוזות ב-`ModularTrackAssembler.Assemble(...)`.

---

## יצירת אסטים ב-Blender (ידני + MCP)

### מבנה קובץ `.blend` לכל פלאח

```
GEO_Track_S40          ← משטח אספלט (רוחב 40 m בקנה מידה Unity)
GEO_Shoulder_L/R       ← שוליים (אופציונלי — Unity יכול גם לייצר)
EMPTY_ENTRY            ← (0, 0, 0), ציר Y למעלה, -Z קדימה ב-Unity = +Y ב-Blender Z-up
EMPTY_EXIT             ← מיקום וסיבוב לפי הטבלה בקטלוג
```

**Blender** = Z למעלה. **Unity** = Y למעלה.  
בייצוא FBX: סמן **Y Up**, סקלה 1, Apply Transforms.

### סקריפט ליצירת פלאח ישר ב-Blender

הרץ דרך **Blender MCP** (או Scripting → Run):

נתיב: `Tools/Blender/create_track_pieces.py`

```bash
# בטרמינל Blender או דרך MCP execute_python
blender --background --python Tools/Blender/create_track_pieces.py
```

הסקריפט יוצר:
- `Assets/_Project/Art/TrackPieces/GEO_Track_S40.fbx` (אחרי ייצוא)
- Empties בשם `ENTRY` / `EXIT` במיקומים הנכונים

### שימוש ב-Blender MCP (Cursor)

1. הפעל Blender עם תוסף **Blender MCP** (סביבה מבודדת — ראה `mcp-usage.mdc`).
2. בקש מהסוכן: “הרץ את `create_track_pieces.py` וייצא FBX ל-`Assets/_Project/Art/TrackPieces`”.
3. ב-Unity: גרור FBX → Prefab עם `TrackPieceMarker` + `PieceId` מתאים.

> **הערה:** כרגע אין שרת Blender MCP מחובר בפרויקט הזה; הסקריפט מוכן — צריך להפעיל Blender MCP מקומית.

### אופטימיזציה לנייד

אחרי יצירה, השתמש ב-skill `blender-mcp-optimizer`:
- Decimate מדרונות שלא נראים במשחק
- שמות: `GEO-Track-S40`, `MAT-Asphalt`
- יעד: < 2k tris לפלאח ישר

---

## ארכיטקטורה (למה זה לא “שובר” כמו קודם)

```
[פלאח 1]──EXIT→ENTRY──[פלאח 2]──…──→ סגירה
              ↓
     קו מרכז 3D אחד (Merge)
              ↓
     FlatLoopTrackMesh (רצועה רציפה)
              ↓
     Shoulder + Rumble + Fence
```

אין Catmull-Rom חופשי, אין Frenet flips — רק חיבור גאומטרי מדויק.

---

## קבצים רלוונטיים

| קובץ | תפקיד |
|------|--------|
| `TrackPieceCatalog.cs` | ספריית פלאחים |
| `ModularTrackAssembler.cs` | מיזוג לפוליגון מרכז |
| `ModularLoopTrackBuilder.cs` | תפריט Editor 07 |
| `ModularTrackSceneBaker.cs` | אפייה ידנית 08 |
| `TrackPieceMarker.cs` | סימון פלאח בסצנה |
| `LoopTrackDressingBuilder.BuildModularRaceEdges` | שול + אדום-לבן + גדר |
