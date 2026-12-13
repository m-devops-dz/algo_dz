using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using AlgoDZ.Core.Diagnostics;

namespace AlgoDZ.App.Localization
{
    public enum UiLanguage
    {
        Arabic,
        French,
        English
    }

    public sealed class LocalizationService : INotifyPropertyChanged
    {
        public static LocalizationService Instance { get; } = new LocalizationService();

        private UiLanguage _currentLanguage = UiLanguage.Arabic;

        public UiLanguage CurrentLanguage
        {
            get => _currentLanguage;
            set
            {
                if (_currentLanguage != value)
                {
                    _currentLanguage = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirection)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
                    LanguageChanged?.Invoke();
                }
            }
        }

        public FlowDirection FlowDirection => CurrentLanguage == UiLanguage.Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        public event PropertyChangedEventHandler PropertyChanged;
        public event Action LanguageChanged;

        public string this[string key] => Get(key);

        public string Get(string key)
        {
            if (Strings.TryGetValue(key, out var entry))
            {
                switch (CurrentLanguage)
                {
                    case UiLanguage.Arabic: return entry.Ar;
                    case UiLanguage.French: return entry.Fr;
                    default: return entry.En;
                }
            }
            return key;
        }

        public string FormatMessage(string key, string fallback, params object[] args)
        {
            if (!string.IsNullOrEmpty(key) && Strings.ContainsKey(key))
            {
                string template = Get(key);
                try
                {
                    return string.Format(template, args ?? Array.Empty<object>());
                }
                catch
                {
                    return template;
                }
            }
            return fallback ?? key ?? string.Empty;
        }

        public string FormatDiagnostic(DiagnosticMessage d)
        {
            if (d == null) return string.Empty;
            string prefix = d.LineNumber.HasValue
                ? string.Format(Get("DiagLinePrefix"), d.LineNumber.Value) + " "
                : "";
            return prefix + FormatMessage(d.MessageKey, d.FallbackMessage, d.Args);
        }

        private sealed class Entry
        {
            public string Ar;
            public string Fr;
            public string En;
            public Entry(string ar, string fr, string en) { Ar = ar; Fr = fr; En = en; }
        }

        private static readonly Dictionary<string, Entry> Strings = new Dictionary<string, Entry>
        {
            // App & Menus
            ["AppTitle"] = new Entry("AlgoDZ — محرر الخوارزميات والمخططات الانسيابية", "AlgoDZ — Algorithmes & Organigrammes", "AlgoDZ — Algorithms & Flowcharts"),
            ["MenuFile"] = new Entry("ملف", "Fichier", "File"),
            ["MenuNewTextual"] = new Entry("مشروع خوارزمية كتابية جديد", "Nouvel Algorithme (texte)", "New Textual Algorithm"),
            ["MenuNewFlowchart"] = new Entry("مشروع مخطط انسيابي جديد", "Nouvel Organigramme (LARP)", "New Flowchart (LARP)"),
            ["MenuOpen"] = new Entry("فتح مشروع...", "Ouvrir...", "Open..."),
            ["MenuSave"] = new Entry("حفظ", "Enregistrer", "Save"),
            ["MenuSaveAs"] = new Entry("حفظ باسم...", "Enregistrer sous...", "Save As..."),
            ["MenuExportPng"] = new Entry("تصدير المخطط كصورة PNG...", "Exporter en PNG...", "Export Flowchart PNG..."),
            ["MenuExportPdf"] = new Entry("طباعة / تصدير PDF...", "Imprimer / Exporter PDF...", "Print / Export PDF..."),
            ["MenuExit"] = new Entry("خروج", "Quitter", "Exit"),

            ["MenuMode"] = new Entry("الوضع والتحويل", "Mode & Conversion", "Mode & Convert"),
            ["BtnConvertToTextual"] = new Entry("تحويل إلى خوارزمية كتابية", "Convertir en Algorithme", "Convert to Algorithm"),
            ["BtnConvertToFlowchart"] = new Entry("تحويل إلى مخطط انسيابي", "Convertir en Organigramme", "Convert to Flowchart"),

            ["LblUiLang"] = new Entry("الواجهة:", "Interface :", "UI:"),
            ["LblCodeLang"] = new Entry("التعليمات:", "Instructions :", "Keywords:"),
            ["LblAssignOp"] = new Entry("الإسناد:", "Affectation :", "Assign:"),
            ["LblSpeed"] = new Entry("السرعة:", "Vitesse :", "Speed:"),
            ["LblAlgoName"] = new Entry("اسم الخوارزمية:", "Nom :", "Algorithm:"),

            // Toolbar
            ["BtnNewAlgo"] = new Entry("خوارزمية جديدة", "Nouvel Algo", "New Algo"),
            ["BtnNewFlow"] = new Entry("مخطط جديد", "Nouvel Organig.", "New Flowchart"),
            ["BtnOpen"] = new Entry("فتح", "Ouvrir", "Open"),
            ["BtnSave"] = new Entry("حفظ", "Sauver", "Save"),
            ["BtnRun"] = new Entry("تشغيل", "Exécuter", "Run"),
            ["BtnStep"] = new Entry("خطوة بخطوة", "Pas à pas", "Step"),
            ["BtnStop"] = new Entry("إيقاف", "Arrêter", "Stop"),
            ["BtnCheck"] = new Entry("فحص", "Vérifier", "Check"),
            ["BtnPng"] = new Entry("PNG", "PNG", "PNG"),
            ["BtnPdf"] = new Entry("PDF / طباعة", "PDF / Imprimer", "PDF / Print"),

            // Modes & Tabs
            ["ModeTextualBadge"] = new Entry("وضع الخوارزمية الكتابية (Algobox)", "Mode Algorithme (Algobox)", "Textual Algorithm Mode"),
            ["ModeFlowchartBadge"] = new Entry("وضع المخطط الانسيابي (LARP)", "Mode Organigramme (LARP)", "Flowchart Mode (LARP)"),
            ["TabStructuredMode"] = new Entry("الوضع المنظّم (سحب وإفلات)", "Mode normal (Glisser-Déposer)", "Structured Mode (Drag & Drop)"),
            ["TabFreeTextMode"] = new Entry("المحرر النصي الحر", "Mode éditeur texte", "Free Text Editor"),
            ["BtnApplyFreeText"] = new Entry("تطبيق الكود النصي", "Appliquer le code", "Apply Text Code"),

            // Palette & Instructions
            ["PaletteTitle"] = new Entry("لوحة التعليمات (اسحب أو انقر)", "Instructions (Glisser ou Cliquer)", "Instructions (Drag or Click)"),
            ["FlowPaletteTitle"] = new Entry("قوالب المخطط (اسحب للنقاط)", "Modèles (Glisser sur les points)", "Templates (Drag to dots)"),
            ["BtnAddVar"] = new Entry("+ تصريح بمتغير (var)", "+ Déclarer variable (var)", "+ Declare Variable (var)"),
            ["BtnAddConst"] = new Entry("+ تصريح بثابت (const)", "+ Déclarer constante (const)", "+ Declare Constant (const)"),
            ["InsRead"] = new Entry("قراءة (Read / Lire)", "Lire (Read)", "Read Input"),
            ["InsWrite"] = new Entry("كتابة (Write / Écrire)", "Écrire (Write)", "Write Output"),
            ["InsAssign"] = new Entry("إسناد قيمة (Assign)", "Affectation", "Assignment"),
            ["InsIf"] = new Entry("شرط (If / Si)", "Condition Si", "If Condition"),
            ["InsIfElse"] = new Entry("شرط مع وإلا (If-Else)", "Condition Si...Sinon", "If...Else"),
            ["InsFor"] = new Entry("حلقة (For / Pour)", "Boucle Pour", "For Loop"),
            ["InsWhile"] = new Entry("حلقة (While / TantQue)", "Boucle TantQue", "While Loop"),
            ["InsComment"] = new Entry("تعليق (Comment)", "Commentaire", "Comment"),

            ["BtnEditStmt"] = new Entry("تعديل التعليمة", "Modifier", "Edit"),
            ["BtnDeleteStmt"] = new Entry("حذف التعليمة", "Supprimer", "Delete"),
            ["BtnMoveUp"] = new Entry("أعلى", "Monter", "Up"),
            ["BtnMoveDown"] = new Entry("أسفل", "Descendre", "Down"),

            // Declarations
            ["DeclHeader"] = new Entry("التصريحات (المتغيرات والثوابت)", "Déclarations (Variables & Constantes)", "Declarations (Vars & Consts)"),
            ["ColName"] = new Entry("الاسم", "Nom", "Name"),
            ["ColType"] = new Entry("النوع", "Type", "Type"),
            ["ColValue"] = new Entry("القيمة", "Valeur", "Value"),
            ["ColKind"] = new Entry("الصنف", "Nature", "Kind"),
            ["ColStep"] = new Entry("الخطوة", "Étape", "Step"),
            ["ColAction"] = new Entry("التعليمة", "Instruction", "Instruction"),

            // Execution Panel
            ["ConsoleHeader"] = new Entry("شاشة التنفيذ (Console)", "Console d'exécution", "Execution Console"),
            ["ConsoleErrorPrefix"] = new Entry("خطأ: ", "ERREUR : ", "ERROR: "),
            ["WatchHeader"] = new Entry("جدول تتبع المتغيرات", "Table de trace / Variables", "Variables Watch / Trace"),
            ["TabWatchVars"] = new Entry("المتغيرات", "Variables", "Variables"),
            ["TabTraceLog"] = new Entry("التتبع", "Trace", "Trace"),
            ["DiagnosticsHeader"] = new Entry("الأخطاء والتحذيرات", "Erreurs et Avertissements", "Errors & Warnings"),
            ["BtnSendInput"] = new Entry("إدخال", "Valider", "Enter"),
            ["PromptEnterValue"] = new Entry("أدخل قيمة المتغير {0} ({1}):", "Entrer la valeur de {0} ({1}) :", "Enter value for {0} ({1}):"),
            ["PromptEnterValueNoType"] = new Entry("أدخل قيمة المتغير {0}:", "Entrer la valeur de {0} :", "Enter value for {0}:"),
            ["MsgExecStarted"] = new Entry("*** بدأ تنفيذ الخوارزمية ***", "*** Algorithme lancé ***", "*** Algorithm started ***"),
            ["MsgExecFinished"] = new Entry("*** انتهى التنفيذ بنجاح ***", "*** Algorithme terminé ***", "*** Algorithm finished ***"),
            ["MsgExecStopped"] = new Entry("*** تم إيقاف التنفيذ ***", "*** Exécution arrêtée ***", "*** Execution stopped ***"),
            ["MsgCheckOk"] = new Entry("لا توجد أخطاء. الخوارزمية جاهزة للتنفيذ.", "Aucune erreur. L'algorithme est prêt.", "No errors found. Ready to run."),

            // Dialogs
            ["BtnOk"] = new Entry("موافق", "OK", "OK"),
            ["BtnCancel"] = new Entry("إلغاء", "Annuler", "Cancel"),
            ["BtnInsertVar"] = new Entry("إدراج متغير", "Insérer variable", "Insert Variable"),
            ["BtnAddText"] = new Entry("+ إضافة نص", "+ Ajouter texte", "+ Add Text"),
            ["BtnAddExpr"] = new Entry("+ إضافة متغير/تعبير", "+ Ajouter var/calcul", "+ Add Var/Expr"),
            ["BtnUpdateItem"] = new Entry("تحديث المحدد", "Mettre à jour", "Update"),
            ["BtnRemoveItem"] = new Entry("حذف المحدد", "Supprimer", "Remove"),
            ["MenuChangeType"] = new Entry("تغيير النوع إلى", "Changer le type en", "Change type to"),
            ["MenuEditVar"] = new Entry("تعديل {0}", "Modifier {0}", "Edit {0}"),
            ["MenuDeleteVar"] = new Entry("حذف {0}", "Supprimer {0}", "Delete {0}"),
            ["LblVarName"] = new Entry("اسم المتغير:", "Nom de la variable :", "Variable Name:"),
            ["LblConstName"] = new Entry("اسم الثابت:", "Nom de la constante :", "Constant Name:"),
            ["LblVarType"] = new Entry("النوع:", "Type :", "Data Type:"),
            ["LblExpression"] = new Entry("التعبير / القيمة:", "Expression / Valeur :", "Expression / Value:"),
            ["LblCondition"] = new Entry("الشرط:", "Condition :", "Condition:"),
            ["LblHasElse"] = new Entry("تضمين فرع «وإلا» (Else / Sinon)", "Inclure la branche Sinon (Else)", "Include Else branch"),
            ["LblAddNewLine"] = new Entry("إضافة سطر جديد (العودة إلى السطر)", "Ajouter un retour à la ligne", "Add a new line"),
            ["LblStartVal"] = new Entry("القيمة الابتدائية (من):", "Valeur initiale (de) :", "Start value (from):"),
            ["LblEndVal"] = new Entry("القيمة النهائية (إلى):", "Valeur finale (à) :", "End value (to):"),
            ["LblStepVal"] = new Entry("الخطوة (اختياري، الافتراضي 1):", "Pas (optionnel, défaut 1) :", "Step (optional, default 1):"),
            ["LblComment"] = new Entry("نص التعليق:", "Texte du commentaire :", "Comment text:"),
            ["LblWriteItems"] = new Entry("عناصر الطباعة (نص بين علامتي تنصيص أو متغير/تعبير):", "Éléments à afficher (texte entre guillemets ou variable/calcul) :", "Items to write (quoted text or variable/expression):"),
            ["DlgConvertTitle"] = new Entry("تأكيد أنواع المتغيرات للتحويل", "Confirmer les types des variables", "Confirm Variable Types"),
            ["DlgConvertHint"] = new Entry("تم استنتاج المتغيرات المستخدمة في المخطط الانسيابي. اختر النوع المناسب لكل متغير قبل الانتقال للخوارزمية الكتابية:", "Les variables utilisées dans l'organigramme ont été détectées. Choisissez le type de chacune :", "Variables used in the flowchart were detected. Choose the type for each:"),
            ["QuickOpsHint"] = new Entry("أزرار سريعة (لتقليل الكتابة):", "Boutons rapides (sans saisie) :", "Quick insert buttons:"),

            // Flowchart Hints
            ["FlowStart"] = new Entry("START / بداية", "DÉBUT", "START"),
            ["FlowEnd"] = new Entry("END / نهاية", "FIN", "END"),
            ["FlowTrue"] = new Entry("صحيح (T)", "Vrai", "True"),
            ["FlowFalse"] = new Entry("خطأ (F)", "Faux", "False"),
            ["FlowHint"] = new Entry("اسحب شكلاً من لوحة القوالب وأفلته فوق أي نقطة دائرية في المخطط، أو انقر مرتين على أي شكل لتعديله.", "Glissez un modèle sur un point du diagramme, ou double-cliquez sur un bloc pour le modifier.", "Drag a template onto any circular dot, or double-click a block to edit it."),

            // Localized Diagnostics
            ["ERR_UNDECLARED_VAR"] = new Entry("المتغير '{0}' غير مصرّح به.", "La variable '{0}' n'est pas déclarée.", "Variable '{0}' is not declared."),
            ["ERR_UNINITIALIZED_VAR"] = new Entry("المتغير '{0}' مستخدم قبل إسناد قيمة له.", "La variable '{0}' est utilisée sans valeur.", "Variable '{0}' is used before initialization."),
            ["ERR_TYPE_MISMATCH"] = new Entry("عدم توافق في النوع: لا يمكن إسناد '{0}' إلى '{1}'.", "Type incompatible : impossible d'affecter '{0}' à '{1}'.", "Type mismatch: cannot assign '{0}' to '{1}'."),
            ["ERR_MODIFY_CONST"] = new Entry("لا يمكن تعديل الثابت '{0}'.", "Impossible de modifier la constante '{0}'.", "Cannot modify constant '{0}'."),
            ["ERR_DUPLICATE_DECL"] = new Entry("تصريح مكرر للاسم '{0}'.", "Déclaration en double pour '{0}'.", "Duplicate declaration for '{0}'."),
            ["ERR_DIV_BY_ZERO"] = new Entry("خطأ: القسمة على صفر.", "Erreur : division par zéro.", "Error: division by zero."),
            ["ERR_SQRT_NEGATIVE"] = new Entry("خطأ: لا يمكن حساب الجذر التربيعي لعدد سالب.", "Erreur : racine carrée d'un nombre négatif.", "Error: square root of negative number."),
            ["ERR_INFINITE_LOOP"] = new Entry("تم إيقاف التنفيذ: تجاوز الحد الأقصى للخطوات ({0}) — احتمال وجود حلقة لانهائية.", "Exécution arrêtée : limite de {0} étapes dépassée (boucle infinie ?).", "Execution stopped: exceeded {0} steps (possible infinite loop)."),
            ["ERR_INVALID_INPUT"] = new Entry("قيمة غير صالحة '{0}' للمتغير '{1}' من النوع '{2}'.", "Valeur invalide '{0}' pour '{1}' de type '{2}'.", "Invalid input '{0}' for '{1}' of type '{2}'."),
            ["ERR_COND_NOT_BOOL"] = new Entry("الشرط يجب أن يكون منطقياً (boolean) وليس '{0}'.", "La condition doit être booléenne, pas '{0}'.", "Condition must be boolean, got '{0}'."),
            ["ERR_NOT_NUMERIC"] = new Entry("التعبير يجب أن يكون عددياً.", "L'expression doit être numérique.", "Expression must be numeric."),
            ["ERR_NOT_BOOLEAN"] = new Entry("التعبير يجب أن يكون منطقياً.", "L'expression doit être booléenne.", "Expression must be boolean."),
            ["ERR_EMPTY_EXPR"] = new Entry("التعبير فارغ.", "L'expression est vide.", "Expression is empty."),
            ["ERR_FOR_ZERO_STEP"] = new Entry("خطوة الحلقة For لا يمكن أن تساوي الصفر.", "Le pas de la boucle Pour ne peut pas être zéro.", "For loop step cannot be zero."),
            ["DiagLinePrefix"] = new Entry("[السطر {0}]", "[Ligne {0}]", "[Line {0}]"),
            ["ERR_SPACED_OPERATOR"] = new Entry("رمز غير صالح '{0} {1}': لا تضع فراغاً بين الرمزين (استعمل '{0}{1}').", "Opérateur invalide '{0} {1}' : ne mettez pas d'espace (utilisez '{0}{1}').", "Invalid operator '{0} {1}': do not put a space between symbols (use '{0}{1}')."),
            ["ERR_UNEXPECTED_TOKEN"] = new Entry("رمز غير متوقع '{0}'.", "Symbole inattendu '{0}'.", "Unexpected token '{0}'."),
            ["ERR_UNEXPECTED_CHAR"] = new Entry("حرف غير متوقع '{0}'.", "Caractère inattendu '{0}'.", "Unexpected character '{0}'."),
            ["ERR_MISSING_RPAREN"] = new Entry("قوس الإغلاق ')' مفقود.", "Parenthèse fermante ')' manquante.", "Missing closing parenthesis ')'."),
            ["ERR_UNTERMINATED_STRING"] = new Entry("سلسلة نصية غير مغلقة (ينقص \").", "Chaîne de caractères non fermée (\").", "Unterminated string literal."),
            ["ERR_UNTERMINATED_CHAR"] = new Entry("حرف غير مغلق (ينقص ').", "Caractère non fermé (').", "Unterminated character literal."),
            ["ERR_INVALID_COMPARISON"] = new Entry("لا يمكن المقارنة بين النوعين '{0}' و '{1}'.", "Impossible de comparer '{0}' et '{1}'.", "Cannot compare '{0}' and '{1}'."),
            ["ERR_UNKNOWN_FUNC"] = new Entry("دالة غير معروفة '{0}'.", "Fonction inconnue '{0}'.", "Unknown function '{0}'."),
            ["ERR_ID_EMPTY"] = new Entry("اسم المعرّف لا يمكن أن يكون فارغاً.", "Le nom de l'identificateur ne peut pas être vide.", "Identifier name cannot be empty."),
            ["ERR_ID_SPACE"] = new Entry("اسم المعرّف '{0}' غير صالح: لا يمكن للاسم أن يحتوي على فراغ (مسافة).", "Identificateur '{0}' invalide : les espaces ne sont pas autorisés.", "Invalid identifier '{0}': spaces are not allowed."),
            ["ERR_ID_START_LETTER"] = new Entry("اسم المعرّف '{0}' غير صالح: يجب أن تبدأ التسمية بحرف (A-Z أو a-z).", "Identificateur '{0}' invalide : le nom doit commencer par une lettre (A-Z ou a-z).", "Invalid identifier '{0}': must start with a letter (A-Z or a-z)."),
            ["ERR_ID_INVALID_CHARS"] = new Entry("اسم المعرّف '{0}' غير صالح: يُسمح فقط بالحروف (A-Z، a-z)، الأرقام (0-9) والرمز (_) فقط.", "Identificateur '{0}' invalide : seuls les lettres (A-Z, a-z), chiffres (0-9) et '_' sont autorisés.", "Invalid identifier '{0}': only letters (A-Z, a-z), digits (0-9), and '_' are allowed."),
            ["ERR_ID_RESERVED_KEYWORD"] = new Entry("اسم المعرّف '{0}' غير صالح: لا يمكن استعمال كلمة محجوزة كاسم معرّف.", "Identificateur '{0}' invalide : impossible d'utiliser un mot réservé.", "Invalid identifier '{0}': reserved keywords cannot be used as names.")
        };
    }
}
