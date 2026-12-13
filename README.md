# AlgoDZ

بديل موحّد وخفيف لبرمجيتي **Algobox** و **LARP** موجّه لتلاميذ وأساتذة المعلوماتية في الجزائر، متوافق مع **Windows 7 (32-bit / 64-bit)** وما فوق كنسخة محمولة (Portable).

A unified, lightweight Windows 7+ desktop alternative to **Algobox** and **LARP** designed for Algerian high school algorithmics students and teachers.

## الميزات الرئيسية | Features

- **وضعان منفصلان مع تحويل يدوي (Flowchart ↔ Textual Algorithm):**
  - **المخطط الانسيابي (LARP):** لوحة قوالب بالأشكال القياسية فقط (مستطيل الإسناد، متوازي أضلاع Read/Write، معيّن الشرط مع `صحيح` يمين و`خطأ` يسار، حلقات `While` و`For`)، سحب وإفلات على نقاط الإدراج، ونقل التعليمات بين الفروع والحلقات.
  - **الخوارزمية الكتابية (Algobox):** الصيغة النظامية الجزائرية (`Algorithm ... var ... start ... end`) مع التمييز الصارم بين أنواع المتغيرات (`integer`, `real`, `string`, `char`, `boolean`) والثوابت (`const`)، السحب والإفلات لتقليل الكتابة، ومحرر نصي حر اختياري.
- **فصل لغة الواجهة عن لغة التعليمات:** واجهة بالعربية (RTL) أو الفرنسية أو الإنجليزية، وتعليمات برمجية بالإنجليزية أو الفرنسية مع اختيار رمز الإسناد (`=` أو `←` أو `:=`).
- **التنفيذ والتتبع:** شاشة Console، تنفيذ خطوة بخطوة مع تظليل التعليمة النشطة، جدول تتبع المتغيرات (Watch / Trace)، وحماية من الحلقات اللانهائية.
- **الحفظ والتصدير:** حفظ/فتح مشاريع `.algdz`، تصدير المخطط كصورة `PNG`، وطباعة/تصدير كـ `PDF`.

## البناء والتشغيل | Build & Run

المتطلبات: `.NET SDK` (للبناء) و `.NET Framework 4.7.2` (للتشغيل على Windows 7 SP1+).

```powershell
dotnet build AlgoDZ.sln -c Release
dotnet run --project tests/AlgoDZ.Core.Tests/AlgoDZ.Core.Tests.csproj -c Release
```

الملف التنفيذي المحمول ينتج في:
`src\AlgoDZ.App\bin\Release\net472\AlgoDZ.exe`
