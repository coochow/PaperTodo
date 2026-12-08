using System.Globalization;
using System.Resources;
using System.Collections.Generic;

namespace PaperTodo;

public static class Strings
{
    private static readonly ResourceManager Manager = new("PaperTodo.Resources.Strings", typeof(Strings).Assembly);

    private static readonly IReadOnlyDictionary<string, string[]> Supplemental =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["SettingsUiLanguage"] = ["界面语言", "Interface language", "表示言語", "인터페이스 언어"],
            ["TipSettingsUiLanguage"] = ["选择界面语言；重启 PaperTodo 后生效。", "Choose the interface language; restart PaperTodo to apply.", "表示言語を選択します。PaperTodo の再起動後に反映されます。", "인터페이스 언어를 선택합니다. PaperTodo를 다시 시작하면 적용됩니다."],
            ["UiLanguageSystem"] = ["跟随系统", "Follow system", "システムに従う", "시스템 설정 따름"],
            ["UiLanguageZhHans"] = ["简体中文", "简体中文", "简体中文", "简体中文"],
            ["UiLanguageEnglish"] = ["English", "English", "English", "English"],
            ["UiLanguageJapanese"] = ["日本語", "日本語", "日本語", "日本語"],
            ["UiLanguageKorean"] = ["한국어", "한국어", "한국어", "한국어"],
            ["SettingsDistinguishNumpadShortcutDigits"] = ["区分小键盘数字键", "Distinguish numpad digits", "テンキー数字を区別", "숫자 키패드 숫자 구분"],
            ["TipSettingsDistinguishNumpadShortcutDigits"] = ["开启后数字键与小键盘数字键可分别注册；关闭后两者混合响应，但不会修改已保存的快捷键。快速启动侧边胶囊不受影响。", "When enabled, number-row and numpad digits can be registered separately. When disabled, either key triggers the stored binding without rewriting it. Edge quick-launch sequences are unchanged.", "オンでは数字列とテンキーを別々に登録できます。オフでは保存値を書き換えず両方で反応します。端のクイック起動シーケンスには影響しません。", "켜면 숫자열과 숫자 키패드를 따로 등록할 수 있습니다. 끄면 저장된 값을 바꾸지 않고 둘 다 반응합니다. 가장자리 빠른 실행 시퀀스에는 영향을 주지 않습니다."],
            ["ShortcutNumpadModeConflictTitle"] = ["小键盘快捷键冲突", "Numpad shortcut conflict", "テンキーショートカットの競合", "숫자 키패드 단축키 충돌"],
            ["ShortcutNumpadModeConflictMessage"] = ["无法切换小键盘模式：现有快捷键存在数字键/小键盘冲突，或混合响应所需的组合已被其他程序占用。现有快捷键不会被修改。", "The numpad mode could not be changed because existing bindings conflict across number-row/numpad digits, or a required mixed-mode combination is already owned by another app. Existing bindings were not changed.", "既存の数字列/テンキー割り当てが競合しているか、混合応答に必要な組み合わせを他のアプリが使用しているため切り替えできません。既存の割り当ては変更されません。", "기존 숫자열/숫자 키패드 바인딩이 충돌하거나 혼합 응답에 필요한 조합을 다른 앱이 사용 중이라 모드를 변경할 수 없습니다. 기존 바인딩은 변경되지 않습니다."],
            ["LabsAdvancedShortcuts"] = ["高级快捷键", "Advanced shortcuts", "高度なショートカット", "고급 바로 가기"],
            ["LabsFocusInactiveGroup"] = ["失焦", "Inactive", "非アクティブ", "비활성"],
            // Custom patch (dev branch): persistent-opacity + immersive strings.
            ["LabsFocusPersistentGroup"] = ["常驻透明", "Persistent", "常時", "상시"],
            ["LabsEnablePersistentPaperOpacity"] = ["纸片常驻半透明", "Always fade papers", "紙を常に半透明", "메모 항상 반투명"],
            ["TipLabsPersistentPaperOpacity"] = ["展开的纸片任何时候都保持半透明（含编辑时）；适合把纸片当悬浮参考卡贴在其他内容上方。默认纸张与文字一起变淡；开启“纸张与文字分别设置”后可只淡化纸张、保持文字清晰。", "Expanded papers stay semi-transparent at all times, including while editing; useful as floating reference cards over other content. Paper and text fade together by default; enable Separate paper and text to fade only the paper and keep text crisp.", "展開された紙は編集中を含め常に半透明になります。他のコンテンツの上に浮かぶ参考カードに向いています。既定では紙と文字が一緒に薄くなります。「紙と文字を別々に」を有効にすると、紙だけを薄くして文字を鮮明に保てます。", "펼쳐진 메모는 편집 중을 포함해 항상 반투명하게 유지됩니다. 다른 콘텐츠 위에 떠 있는 참조 카드로 활용하기 좋습니다. 기본값은 메모와 글자가 함께 옅어지며, '메모와 글자 따로'를 켜면 메모만 투명하게 하고 글자는 선명하게 유지할 수 있습니다."],
            ["LabsPersistentOpacitySeparate"] = ["纸张与文字分别设置", "Separate paper and text", "紙と文字を別々に", "메모와 글자 따로"],
            ["LabsPersistentTextOpacityLevel"] = ["文字透明度", "Text opacity", "文字の透明度", "글자 투명도"],
            ["ShortcutCollapseExpandedPapers"] = ["收起/展开全部纸片（胶囊不动）", "Collapse/restore papers (capsules stay)", "紙を折りたたみ/復元（カプセル維持）", "메모 접기/복원(캡슐 유지)"],
            ["LabsPersistentPaperOpacityLevel"] = ["纸片常驻透明度", "Persistent paper opacity", "紙の常時透明度", "메모 상시 투명도"],
            ["LabsFocusRestingGroup"] = ["静置", "Resting", "静置", "유휴"],
            ["LabsDockedCapsuleBehavior"] = ["贴边胶囊", "Docked capsules", "端のカプセル", "가장자리 캡슐"],
            ["LabsFocusRestingOpacity"] = ["静置时自动半透明", "Fade while resting", "静置時に自動で半透明", "유휴 시 자동 반투명"],
            ["TipLabsFocusRestingOpacity"] = ["仅影响普通胶囊和贴边胶囊的静置状态；悬停、激活或拖动时恢复为不透明。默认不影响主胶囊，可在下方选择同时应用。", "Affects ordinary and docked capsules while resting; hover, activation, or dragging restores full opacity. The master capsule is excluded by default and can be included below.", "通常カプセルと端のカプセルの静置時だけ半透明にし、ホバー・アクティブ化・ドラッグで不透明に戻します。マスターカプセルは既定では対象外で、下の項目から含められます。", "일반 캡슐과 가장자리 캡슐의 유휴 상태에만 적용되며, 호버·활성화·드래그 시 불투명하게 돌아옵니다. 마스터 캡슐은 기본적으로 제외되며 아래에서 포함할 수 있습니다."],
            ["LabsFocusRestingIncludeMaster"] = ["主胶囊也透明", "Include master capsule", "マスターカプセルにも適用", "마스터 캡슐도 투명"],
            ["LabsFocusRestingAlways"] = ["激活时也保持透明", "Keep transparent while active", "操作中も透明を維持", "활성 상태에서도 투명 유지"],
            ["TipLabsWindowTetheringFixed"] = ["展开纸片后，把顶栏的窗口绑定按钮拖到其他软件窗口并松手，纸片会贴边并跟随移动；折叠与重新展开会保持同一绑定。目标窗口最小化或隐藏时纸片会暂时隐藏并等待恢复；等待期间手动显示纸片会解除绑定。", "After expanding a paper, drag its top-bar window-binding button onto another app window and release to attach and follow it. Folding and expanding keep the same binding. If the target is minimized or hidden, the paper waits hidden and returns with the target; explicitly showing it while waiting detaches the binding.", "紙を展開した後、上部バーのウィンドウ連携ボタンを別アプリのウィンドウへドラッグして離すと、そのウィンドウに沿って追従します。折りたたみと再展開でも同じ連携を維持します。対象が最小化または非表示になると紙も一時的に隠れて復帰を待ち、待機中に手動で表示すると連携を解除します。", "메모를 펼친 뒤 상단 바의 창 연결 버튼을 다른 앱 창으로 드래그해 놓으면 해당 창 가장자리에 붙어 따라갑니다. 접고 다시 펼쳐도 같은 연결을 유지합니다. 대상 창이 최소화되거나 숨겨지면 메모도 임시로 숨은 채 복원을 기다리며, 대기 중 수동으로 표시하면 연결을 해제합니다."],
            ["LabsInteractionLock"] = ["交互锁定", "Interaction lock", "操作ロック", "상호 작용 잠금"],
            ["LabsLockAllPapers"] = ["锁定全部便签", "Lock all papers", "すべての紙をロック", "모든 메모 잠금"],
            ["TipLabsLockAllPapers"] = ["切换全部普通与插件便签的交互锁定。", "Toggle interaction lock for all regular and plugin papers.", "通常およびプラグインの紙をすべてロックします。", "일반 및 플러그인 메모를 모두 잠급니다."],
            ["LabsAllowLockIconUnlock"] = ["允许点击锁头解锁", "Allow lock icon to unlock", "ロックアイコンで解除を許可", "잠금 아이콘으로 해제 허용"],
            ["TipLabsAllowLockIconUnlock"] = ["关闭后锁头仅作提示，只能通过快捷键解锁。", "When off, the lock is only an indicator and the shortcut is required to unlock.", "オフの場合、ロックは表示のみで解除にはショートカットが必要です。", "끄면 잠금은 표시만 하며 단축키로만 해제할 수 있습니다."],
            ["LabsUnlockAllPapers"] = ["解锁全部便签", "Unlock all papers", "すべての紙のロックを解除", "모든 메모 잠금 해제"],
            ["LabsShortcutTransparency"] = ["快捷透明度", "Shortcut transparency", "ショートカット透明度", "단축키 투명도"],
            ["LabsShortcutOpacityLevel"] = ["透明度值", "Opacity level", "透明度", "투명도 값"],
            ["LabsAllPapersTransparent"] = ["切换全部纸片透明", "Toggle all papers transparent", "すべての紙の透明を切替", "모든 메모 투명 전환"],
            ["TipLabsAllPapersTransparent"] = ["部分透明时会先统一设为透明；全部已透明时再次按下才取消。", "If only some are transparent, all become transparent; press again only when all are transparent to cancel.", "一部だけ透明な場合はすべて透明にし、全て透明な場合のみ再度押すと解除します。", "일부만 투명하면 모두 투명하게 만들고, 모두 투명할 때 다시 눌러 해제합니다."],
            ["LabsAllCapsulesTransparent"] = ["切换全部胶囊透明", "Toggle all capsules transparent", "すべてのカプセルの透明を切替", "모든 캡슐 투명 전환"],
            ["TipLabsAllCapsulesTransparent"] = ["显式透明优先于空闲半透明，并统一作用于全部胶囊。", "Explicit transparency overrides idle transparency and applies to all capsules.", "明示的な透明度はアイドル透明度より優先され、全カプセルに適用されます。", "명시적 투명도는 유휴 투명도보다 우선하며 모든 캡슐에 적용됩니다."],
            ["LabsCurrentPaperTransparent"] = ["切换当前焦点纸片透明", "Toggle focused paper transparent", "フォーカス中の紙の透明を切替", "현재 포커스 메모 투명 전환"],
            ["TipLabsCurrentPaperTransparent"] = ["只作用于快捷键触发时拥有焦点的普通或插件纸片。", "Affects only the regular or plugin paper focused when the shortcut fires.", "ショートカット実行時にフォーカス中の通常またはプラグインの紙だけに作用します。", "단축키 실행 시 포커스된 일반 또는 플러그인 메모에만 적용됩니다."],
            ["LabsHideInactiveTopBarButtons"] = ["失焦隐藏顶栏按钮", "Hide inactive top-bar buttons", "非アクティブ時に上部ボタンを隠す", "비활성 상단 버튼 숨기기"],
            ["TipLabsHideInactiveTopBarButtons"] = ["纸片失去焦点时隐藏顶栏操作按钮；悬停或重新激活时显示，并保留原布局空间。", "Hide top-bar action buttons while the paper is inactive; reveal them on hover or activation without changing layout.", "紙が非アクティブな間は上部の操作ボタンを隠し、ホバーまたは再アクティブ化で表示します。レイアウト幅は保持します。", "메모가 비활성일 때 상단 작업 버튼을 숨기고, 마우스를 올리거나 다시 활성화하면 표시합니다. 레이아웃 공간은 유지합니다."],
            ["LabsHideInactiveTitleBar"] = ["失焦隐藏标题栏", "Hide inactive title bar", "非アクティブ時にタイトルバーを隠す", "비활성 제목 표시줄 숨기기"],
            ["TipLabsHideInactiveTitleBar"] = ["浮动纸片失焦时淡出标题栏区域，完全隐藏后可点击到后面的窗口；窗口尺寸、正文与底边位置不动，重新激活时恢复。最大化和 Snap 状态保持完整标题栏。", "Fade out the title-bar area when a floating paper becomes inactive. Once fully hidden, clicks pass through to windows behind it. Window size, body and bottom edge stay fixed; activation restores the title bar. Maximized and snapped papers keep the full title bar.", "フローティング紙が非アクティブになるとタイトルバー領域をフェードアウトし、完全に隠れた領域は背後のウィンドウをクリックできます。ウィンドウサイズ、本文と下端の位置は変わらず、再アクティブ化で復元します。最大化・スナップ時はタイトルバーを表示します。", "플로팅 메모가 비활성화되면 제목 표시줄 영역이 서서히 사라지며, 완전히 숨겨진 영역에서는 뒤쪽 창을 클릭할 수 있습니다. 창 크기와 본문 및 아래쪽 위치는 유지되며 다시 활성화하면 복원됩니다. 최대화 및 스냅 상태에서는 전체 제목 표시줄을 유지합니다."],
            ["LabsDockedCapsulesNonTopmost"] = ["允许贴边胶囊非置顶", "Allow docked capsules below topmost", "端に固定したカプセルの非最前面を許可", "가장자리 캡슐 비고정 허용"],
            ["TipLabsDockedCapsulesNonTopmost"] = ["开启后贴边胶囊和主胶囊不再保持置顶；展开纸片仍按自身置顶设置。", "When enabled, docked and master capsules no longer stay topmost; expanded papers keep their own topmost setting.", "有効にすると端のカプセルとマスターカプセルは最前面を維持せず、展開した紙は個別設定に従います。", "켜면 가장자리 및 마스터 캡슐이 항상 위를 유지하지 않으며 펼친 메모는 자체 설정을 따릅니다."],
            ["LabsFocusOpacity"] = ["失焦与静止透明", "Inactive and resting transparency", "非アクティブ・静止時の透明度", "비활성·정지 투명도"],
            ["LabsRestingCapsuleOpacityIncludeMaster"] = ["覆盖主胶囊", "Include master capsule", "マスターカプセルにも適用", "마스터 캡슐에도 적용"],
            ["LabsRestingCapsuleOpacityAlways"] = ["无论是否激活都透明", "Keep transparent while active", "操作中も透明を維持", "활성 상태에서도 투명 유지"],
            ["LabsMcpCopyAiSkill"] = ["复制 AI Skill", "Copy AI skill", "AI Skill をコピー", "AI Skill 복사"],
            ["SettingsShowTodoBottomBar"] = ["显示待办底栏", "Show todo bottom bar", "ToDo の下部バーを表示", "할 일 하단 바 표시"],
            ["TipShowTodoBottomBar"] = ["显示底部快速新建区域；拖动待办时这里会变成删除区。关闭后同时隐藏底栏并禁用拖入删除。", "Show the quick-add bar at the bottom of todo papers. While dragging todos it becomes the delete target; turning this off hides the bar and disables drag-to-delete.", "ToDo の下部にクイック追加バーを表示します。ドラッグ中は削除領域に変わります。オフにするとバーを隠し、ドラッグによる削除も無効になります。", "할 일 하단에 빠른 추가 바를 표시합니다. 드래그 중에는 삭제 영역으로 바뀝니다. 끄면 하단 바가 숨겨지고 드래그 삭제도 비활성화됩니다."],
            ["SettingsAutoMoveCompletedTodosToBottom"] = ["已完成待办自动置底", "Move completed todos to bottom", "完了したToDoを下へ移動", "완료된 할 일을 아래로 이동"],
            ["TipAutoMoveCompletedTodosToBottom"] = ["完成待办时移到已完成区域最上方（越新完成越靠上）；取消完成时移回未完成区域末尾。打开此开关时会把现有已完成项立即归底；开启“自动清除已完成待办”时暂时禁用，但会保留此设置。", "Move a completed todo to the top of the completed group (newest first); restoring it returns it to the end of the active group. Enabling this switch also tidies existing completed items to the bottom at once. Temporarily disabled while auto-clear is on, without forgetting the setting.", "完了時は完了グループの先頭へ移動し（新しく完了したものほど上）、未完了に戻すと未完了グループの末尾へ移動します。スイッチをオンにすると既存の完了項目もすぐに下へ整えます。完了項目の自動削除中は無効になりますが、設定値は保持されます。", "완료하면 완료 그룹의 맨 위로 이동하고(최근 완료한 항목이 더 위), 완료를 취소하면 미완료 그룹의 끝으로 이동합니다. 이 스위치를 켜면 기존 완료 항목도 바로 아래로 정리됩니다. 완료 항목 자동 삭제가 켜져 있으면 잠시 비활성화되지만 설정은 유지됩니다."],
            ["LabsTodoReminderSoundEnabled"] = ["允许提醒声音", "Play reminder sound", "リマインダー音を鳴らす", "미리 알림 소리 허용"],
            ["TipLabsTodoReminderSoundEnabled"] = ["开启后提醒触发时播放声音。程序目录中的有效 papertodo.wav 会优先于所选 Windows 系统声音。", "Play a sound when a reminder fires. A valid papertodo.wav beside the app takes priority over the selected Windows system sound.", "有効にするとリマインダー時に音を鳴らします。アプリと同じフォルダーの有効な papertodo.wav が、選択した Windows システム音より優先されます。", "켜면 미리 알림이 울릴 때 소리를 재생합니다. 프로그램 폴더의 유효한 papertodo.wav가 선택한 Windows 시스템 소리보다 우선합니다."],
            ["LabsTodoReminderSound"] = ["提醒声音", "Reminder sound", "リマインダー音", "미리 알림 소리"],
            ["TipLabsTodoReminderSound"] = ["选择 Windows 系统声音。若程序目录存在可读取的 papertodo.wav，则自动优先使用；文件无效或播放失败时回退到这里的选择。", "Choose a Windows system sound. A readable papertodo.wav beside the app is used first; invalid or failed custom audio falls back to this choice.", "Windows のシステム音を選びます。アプリと同じフォルダーに読み取り可能な papertodo.wav があれば優先し、無効または再生失敗時はこの音へ戻ります。", "Windows 시스템 소리를 선택합니다. 프로그램 폴더에 읽을 수 있는 papertodo.wav가 있으면 우선 사용하며, 유효하지 않거나 재생에 실패하면 이 선택으로 돌아갑니다."],
            ["TodoReminderSoundAsterisk"] = ["提示音", "Asterisk", "通知", "알림"],
            ["TodoReminderSoundBeep"] = ["蜂鸣", "Beep", "ビープ", "비프"],
            ["TodoReminderSoundExclamation"] = ["感叹", "Exclamation", "警告", "경고"],
            ["TodoReminderSoundHand"] = ["严重警告", "Critical stop", "重大な警告", "심각한 경고"],
            ["TodoReminderSoundQuestion"] = ["询问", "Question", "質問", "질문"],
            ["TodoCollapseFold"] = ["收起待办", "Collapse todo", "ToDo を折りたたむ", "할 일 접기"],
            ["TodoExpandFold"] = ["展开待办", "Expand todo", "ToDo を展開", "할 일 펼치기"],
            ["TodoPasteTruncatedTitle"] = ["粘贴内容已截断", "Paste was truncated", "貼り付け内容を切り詰めました", "붙여넣기 내용이 잘렸습니다"],
            ["TodoPasteItemLimitMessage"] = ["本次最多插入前 {0} 条待办，其余未插入。", "Only the first {0} todos were inserted; the rest were not inserted.", "先頭の {0} 件だけを挿入し、残りは挿入しませんでした。", "앞의 {0}개 할 일만 삽입했고 나머지는 삽입하지 않았습니다."],
            ["TodoPasteTextLimitMessage"] = ["待办最多支持 {0} 个字符，超出部分未插入。", "A todo can contain at most {0} characters; excess text was not inserted.", "ToDo は最大 {0} 文字です。超えた部分は挿入しませんでした。", "할 일은 최대 {0}자까지 지원하며 초과한 텍스트는 삽입하지 않았습니다."],
            ["NoteInputLimitTitle"] = ["笔记已达上限", "Note limit reached", "ノートの上限に達しました", "메모 한도에 도달했습니다"],
            ["NoteInputLimitMessage"] = ["笔记最多支持 {0} 个字符。请删除部分内容后再继续输入。", "A note can contain at most {0} characters. Delete some content before typing more.", "ノートは最大 {0} 文字です。続けて入力するには一部の内容を削除してください。", "메모는 최대 {0}자까지 입력할 수 있습니다. 계속 입력하려면 일부 내용을 삭제해 주세요."],
            // Custom patch (dev branch): update check / OTA strings.
            ["UpdateAvailableTitle"] = ["PaperTodo 可更新", "PaperTodo update available", "PaperTodo のアップデート", "PaperTodo 업데이트"],
            ["UpdateAvailableMessage"] = ["新版本 v{0} 已发布，点击查看并升级。", "Version v{0} is available. Click to review and update.", "新バージョン v{0} が利用可能です。クリックして確認・更新します。", "새 버전 v{0}이(가) 있습니다. 클릭해 확인하고 업데이트하세요."],
            ["UpdateCheckEnabled"] = ["启动时自动检查更新", "Check for updates at startup", "起動時にアップデートを確認", "시작 시 업데이트 확인"],
            // Custom patch (dev branch): Markdown export/import.
            ["SettingsDataTransfer"] = ["数据与备份", "Data and backup", "データとバックアップ", "데이터 및 백업"],
            ["TipSettingsDataTransfer"] = ["把全部笔记和待办导出为 Markdown ZIP 备份包，用于备份或换机迁移；导入只会新增纸片，不会覆盖现有内容。导出包含标题、正文、待办文字与完成状态，不包含提醒时间、纸片关联和窗口位置。", "Export all notes and todos as a Markdown ZIP backup for archiving or moving to another machine. Importing only appends new papers and never overwrites existing content. The export keeps titles, note bodies, todo text and done state; reminders, paper links and window positions are not included.", "すべてのノートと ToDo を Markdown ZIP バックアップとして書き出します。バックアップや別 PC への移行に使えます。読み込みは新しい紙を追加するだけで、既存の内容は上書きしません。書き出しにはタイトル、本文、ToDo のテキストと完了状態が含まれ、リマインダー時刻、紙の関連、ウィンドウ位置は含まれません。", "모든 노트와 할 일을 Markdown ZIP 백업으로 내보냅니다. 백업 또는 다른 PC로 이전할 때 사용하세요. 가져오기는 새 메모만 추가하며 기존 내용은 덮어쓰지 않습니다. 내보내기에는 제목, 본문, 할 일 텍스트와 완료 상태가 포함되며 미리 알림 시간, 메모 연결, 창 위치는 포함되지 않습니다."],
            ["DataExportAll"] = ["导出全部为 ZIP…", "Export all to ZIP…", "すべて ZIP へ書き出し…", "모두 ZIP으로 내보내기…"],
            ["DataImport"] = ["从 ZIP / Markdown 导入…", "Import from ZIP / Markdown…", "ZIP / Markdown から読み込み…", "ZIP / Markdown에서 가져오기…"],
            ["DataExportDialogTitle"] = ["导出全部纸片", "Export all papers", "すべての紙を書き出し", "모든 메모 내보내기"],
            ["DataImportDialogTitle"] = ["导入纸片", "Import papers", "紙の読み込み", "메모 가져오기"],
            ["DataZipFileDialogFilter"] = ["ZIP 压缩包 (*.zip)|*.zip|所有文件 (*.*)|*.*", "ZIP archive (*.zip)|*.zip|All files (*.*)|*.*", "ZIP アーカイブ (*.zip)|*.zip|すべてのファイル (*.*)|*.*", "ZIP 압축 파일 (*.zip)|*.zip|모든 파일 (*.*)|*.*"],
            ["DataMarkdownFileDialogFilter"] = ["Markdown 文件 (*.md)|*.md|所有文件 (*.*)|*.*", "Markdown files (*.md)|*.md|All files (*.*)|*.*", "Markdown ファイル (*.md)|*.md|すべてのファイル (*.*)|*.*", "Markdown 파일 (*.md)|*.md|모든 파일 (*.*)|*.*"],
            ["DataImportFileDialogFilter"] = ["PaperTodo 导出包或 Markdown (*.zip;*.md)|*.zip;*.md|PaperTodo 导出包 (*.zip)|*.zip|Markdown 文件 (*.md)|*.md|所有文件 (*.*)|*.*", "PaperTodo package or Markdown (*.zip;*.md)|*.zip;*.md|PaperTodo package (*.zip)|*.zip|Markdown files (*.md)|*.md|All files (*.*)|*.*", "PaperTodo パッケージまたは Markdown (*.zip;*.md)|*.zip;*.md|PaperTodo パッケージ (*.zip)|*.zip|Markdown ファイル (*.md)|*.md|すべてのファイル (*.*)|*.*", "PaperTodo 패키지 또는 Markdown (*.zip;*.md)|*.zip;*.md|PaperTodo 패키지 (*.zip)|*.zip|Markdown 파일 (*.md)|*.md|모든 파일 (*.*)|*.*"],
            ["DataExportEmptyTitle"] = ["没有可导出的内容", "Nothing to export", "書き出す内容がありません", "내보낼 내용이 없습니다"],
            ["DataExportEmpty"] = ["当前还没有笔记或待办。", "There are no notes or todos yet.", "まだノートも ToDo もありません。", "아직 노트나 할 일이 없습니다."],
            ["DataExportSuccessTitle"] = ["导出完成", "Export complete", "書き出し完了", "내보내기 완료"],
            ["DataImportSuccessTitle"] = ["导入完成", "Import complete", "読み込み完了", "가져오기 완료"],
            ["DataTransferFailureTitle"] = ["导入导出失败", "Import/export failed", "読み書きに失敗しました", "가져오기/내보내기 실패"],
            ["DataExportSuccess"] = ["已导出 {0} 张纸片（笔记 {1}、待办 {2}）到：\n{3}", "Exported {0} papers ({1} notes, {2} todos) to:\n{3}", "{0} 枚の紙（ノート {1}、ToDo {2}）を書き出しました:\n{3}", "{0}개 메모({1}개 노트, {2}개 할 일)를 내보냈습니다:\n{3}"],
            ["DataExportPaperDialogTitle"] = ["导出当前纸片", "Export current paper", "現在の紙を書き出し", "현재 메모 내보내기"],
            ["DataExportPaperSuccess"] = ["已导出到：\n{0}", "Exported to:\n{0}", "書き出し先:\n{0}", "내보낸 위치:\n{0}"],
            ["DataExportWarnings"] = ["有 {0} 处图片未能导出，正文已按原文保留。", "{0} image(s) could not be exported; the source text was kept as-is.", "{0} 件の画像を書き出せませんでした。本文は元のまま保持されています。", "{0}개 이미지를 내보내지 못했으며 본문은 원본 그대로 유지되었습니다."],
            ["DataExportFailureMessage"] = ["导出失败：{0}", "Export failed: {0}", "書き出しに失敗しました: {0}", "내보내기 실패: {0}"],
            ["DataImportNone"] = ["没有从所选文件中找到可导入的笔记或待办。", "No importable notes or todos were found in the selected files.", "選択したファイルに読み込めるノートや ToDo が見つかりません。", "선택한 파일에서 가져올 수 있는 노트나 할 일을 찾지 못했습니다."],
            ["DataImportSuccess"] = ["已导入 {0} 张纸片（笔记 {1}、待办 {2}）。", "Imported {0} papers ({1} notes, {2} todos).", "{0} 枚の紙（ノート {1}、ToDo {2}）を読み込みました。", "{0}개 메모({1}개 노트, {2}개 할 일)를 가져왔습니다."],
            ["DataImportSkipped"] = ["另有 {0} 张因达到 200 张上限未导入。", "{0} more paper(s) were skipped because the 200-paper limit was reached.", "上限 200 枚に達したため、残り {0} 枚は読み込みませんでした。", "최대 200개 한도에 도달해 {0}개 메모를 더는 가져오지 않았습니다."],
            ["DataImportFailures"] = ["有 {0} 个文件未能导入：\n{1}", "{0} file(s) could not be imported:\n{1}", "{0} 件のファイルを読み込めませんでした:\n{1}", "{0}개 파일을 가져오지 못했습니다:\n{1}"],
            ["DataImportFailureMessage"] = ["导入失败：{0}", "Import failed: {0}", "読み込みに失敗しました: {0}", "가져오기 실패: {0}"],
            ["DataImportSaveFailed"] = ["保存导入结果失败", "Failed to save the imported paper", "読み込んだ紙を保存できませんでした", "가져온 메모를 저장하지 못했습니다"],
            ["DataImportLimitTitle"] = ["纸片已达上限", "Paper limit reached", "紙の上限に達しました", "메모 한도에 도달했습니다"],
            ["DataImportLimitMessage"] = ["当前已有 200 张纸片，需先删除部分纸片才能继续导入。", "PaperTodo already has 200 papers. Delete some before importing more.", "すでに 200 枚の紙があるため、一部を削除してから読み込んでください。", "이미 메모가 200개 있습니다. 일부를 삭제한 뒤 다시 가져오세요."],
            ["DataImportLimitChoice"] = ["当前最多还能导入 {0} 张，但所选内容有 {1} 张。是否只导入前 {0} 张？", "Only {0} more paper(s) can be imported, but the selection contains {1}. Import the first {0}?", "あと {0} 枚まで読み込めますが、選択内容は {1} 枚です。先頭の {0} 枚だけ読み込みますか？", "최대 {0}개만 더 가져올 수 있지만 선택한 내용은 {1}개입니다. 앞의 {0}개만 가져올까요?"],
            ["DataImportTakeAvailable"] = ["只导入前 {0} 张", "Import the first {0}", "先頭の {0} 枚だけ読み込む", "앞의 {0}개만 가져오기"],
            ["DataCommonCancel"] = ["取消", "Cancel", "キャンセル", "취소"],
            ["DataImportFileTooLarge"] = ["「{0}」超过 20 MB，未导入。", "\"{0}\" is larger than 20 MB and was skipped.", "「{0}」は 20 MB を超えるため読み込めませんでした。", "\"{0}\" 파일이 20 MB를 넘어 가져오지 않았습니다."],
            ["DataImportMalformedFile"] = ["「{0}」的 PaperTodo 元数据已损坏，未导入。", "The PaperTodo metadata in \"{0}\" is malformed; the file was skipped.", "「{0}」の PaperTodo メタデータが壊れているため読み込めませんでした。", "\"{0}\"의 PaperTodo 메타데이터가 손상되어 가져오지 않았습니다."],
            ["DataImportImageWarning"] = ["「{0}」中的图片未能导入，对应链接已保留原样。", "Image \"{0}\" could not be imported; its link was left unchanged.", "「{0}」の画像を読み込めませんでした。リンクは元のまま残します。", "\"{0}\" 이미지를 가져오지 못했으며 링크는 그대로 두었습니다."],
            ["DataExportImageWarning"] = ["「{0}」中的部分图片未能导出，正文已按原文保留。", "Some images in \"{0}\" could not be exported; the source text was kept as-is.", "「{0}」の一部の画像を書き出せませんでした。本文は元のまま保持されています。", "\"{0}\"의 일부 이미지를 내보내지 못했으며 본문은 원본 그대로 유지되었습니다."],
            // Custom patch (dev branch): configurable reminder presets.
            ["TodoReminderRelativeMinutesFormat"] = ["{0} 分钟后", "In {0} minutes", "{0} 分後", "{0}분 후"],
            ["TodoReminderRelativeHoursFormat"] = ["{0} 小时后", "In {0} hours", "{0} 時間後", "{0}시간 후"],
            ["TodoReminderRelativeDaysFormat"] = ["{0} 天后", "In {0} days", "{0} 日後", "{0}일 후"],
            ["LabsTodoReminderRelativePresets"] = ["常用相对时间", "Relative presets", "相対プリセット", "상대 프리셋"],
            ["TipLabsTodoReminderRelativePresets"] = ["用逗号分隔，例如：30分钟, 1小时, 3天, 7天；也支持 30m、1h、3d 与「半小时」。留空时使用默认快捷时间（如 2 小时）和 10 分钟。", "Comma-separated, for example: 30m, 1h, 3d, 7d. Also accepts 30 minutes / 1 hour / 3 days and half an hour. Leave empty for the default quick time (for example 2 hours) and 10 minutes.", "カンマ区切りで指定します。例：30分, 1時間, 3日, 7日（30m / 1h / 3d も可）。空欄の場合は既定のクイック時間（例：2時間）と 10 分を使います。", "쉼표로 구분합니다. 예: 30분, 1시간, 3일, 7일(30m/1h/3d 가능). 비워 두면 기본 빠른 시간(예: 2시간)과 10분을 사용합니다."],
            ["TodoReminderTodayAtFormat"] = ["今天 {0}", "Today {0}", "今日 {0}", "오늘 {0}"],
            ["TodoReminderTomorrowAtFormat"] = ["明天 {0}", "Tomorrow {0}", "明日 {0}", "내일 {0}"],
            ["TodoReminderDayAfterTomorrowAtFormat"] = ["后天 {0}", "Day after tomorrow {0}", "明後日 {0}", "모레 {0}"],
            ["TodoReminderDaysAfterAtFormat"] = ["{0} 天后 {1}", "In {0} days at {1}", "{0} 日後 {1}", "{0}일 후 {1}"],
            ["TodoReminderConfigurePresets"] = ["常用时间设置…", "Configure presets…", "プリセット設定…", "프리셋 설정…"],
            ["LabsTodoReminderAbsolutePresets"] = ["常用指定时刻", "Scheduled time presets", "指定時刻プリセット", "지정 시각 프리셋"],
            ["TipLabsTodoReminderAbsolutePresets"] = ["用逗号分隔。支持 09:00（最近一次今天/明天）、1d 15:00（明天 15:00）、2d 09:00（后天 09:00）；也支持 1天 15点 这种写法。留空时使用默认的明天 10:00、明天 17:00、后天 17:00。", "Comma-separated. Supports 09:00 (next occurrence today/tomorrow), 1d 15:00 (tomorrow at 15:00), 2d 09:00 (the day after tomorrow at 09:00), and forms such as 1 day 15:00. Leave empty for the default tomorrow 10:00, tomorrow 17:00 and the day after tomorrow 17:00.", "カンマ区切りで指定します。09:00（直近の今日/明日）、1d 15:00（明日 15:00）、2d 09:00（明後日 09:00）に対応し、「1日 15:00」の形式も使えます。空欄の場合は既定の明日 10:00、明日 17:00、明後日 17:00 を使います。", "쉼표로 구분합니다. 09:00(가장 가까운 오늘/내일), 1d 15:00(내일 15:00), 2d 09:00(모레 09:00)을 지원하며 '1일 15:00' 형식도 가능합니다. 비워 두면 기본 내일 10:00, 내일 17:00, 모레 17:00을 사용합니다."],
            ["MenuExportMarkdown"] = ["导出为 Markdown…", "Export as Markdown…", "Markdown として書き出し…", "Markdown로 내보내기…"]
        };

    public static string Get(string key)
    {
        var uiCulture = UiLanguages.EffectiveUiCulture;
        var resource = Manager.GetString(key, uiCulture);
        if (resource != null)
        {
            return resource;
        }

        if (!Supplemental.TryGetValue(key, out var values))
        {
            return key;
        }

        return uiCulture.TwoLetterISOLanguageName switch
        {
            "en" => values[1],
            "ja" => values[2],
            "ko" => values[3],
            _ => values[0]
        };
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(UiLanguages.EffectiveCulture, Get(key), args);
    }
}
