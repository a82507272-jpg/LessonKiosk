# כללי פרויקט והנחיות עבודה (Project Rules)

## הרצת פקודות בנייה ופרסום (Build & Publish Guidelines)
* **אין להריץ פקודת `publish` (כגון `dotnet publish` או סקריפט `deploy/build-release.ps1`) באופן יזום/אוטומטי ע"י העוזר לאחר שינויים.**
* תהליך ה-Publish הינו תהליך כבד שגוזל משאבי מערכת וסוללה יקרה.
* אימות תקינות קוד יתבצע בעת הצורך ע"י `dotnet build` או הרצת בדיקות ממוקדות (`dotnet test` / `npm test`) בלבד.
* המשתמש יריץ את פקודת ה-Publish בעצמו כאשר ירצה לבצע בדיקות ידניות על גרסת ה-Release.

## עקרונות פיתוח וקוד (Ponytail Plugin)
* בכל משימת קוד, שינוי, תיקון או סקירה, **חובה להשתמש ב-skill של `ponytail`** (יש לקרוא את הוראות ה-skill מקובץ [`.agent/skills/ponytail/SKILL.md`](file:///c:/Users/temporary.DESKTOP-3K4HB0N/Desktop/shma'ata/.agent/skills/ponytail/SKILL.md) ולפעול לפיהן).
