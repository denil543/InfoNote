# -*- coding: utf-8 -*-
# ============================================================
#  Сборка презентации к проекту «InfoNote» (13 слайдов, 16:9)
#  Структура — по правилам «Презентация проекта»:
#  выступление 3 минуты, одна мысль — один слайд,
#  обязательно: проблема, целевая аудитория, цель и задачи,
#  календарный план, команда, результаты, партнёры, ресурсы.
#  В заметках к слайдам — краткий текст выступления на 3 минуты.
#  Требуется установленный Microsoft PowerPoint.
#  Запуск:  powershell -ExecutionPolicy Bypass -File docs\build-presentation.ps1
# ============================================================
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$shots = Join-Path $root 'docs\screenshots'
$outPptx = Join-Path $root 'Презентация_InfoNote.pptx'
$outPdf = Join-Path $root 'Презентация_InfoNote.pdf'
$exportDir = Join-Path $env:TEMP 'infonote-slides-preview'
$logFile = Join-Path $env:TEMP 'infonote-ppt-build.log'
"start $(Get-Date -Format HH:mm:ss)" | Set-Content -Encoding UTF8 $logFile
function Log($m) { "$(Get-Date -Format HH:mm:ss) $m" | Add-Content -Encoding UTF8 $logFile }

function RGB($r, $g, $b) { return [int]($r + $g * 256 + $b * 65536) }

# ---- палитра приложения InfoNote ----
$BG = RGB 14 16 21
$PANEL = RGB 23 26 34
$PANEL2 = RGB 31 35 46
$PANEL3 = RGB 39 44 58
$LINE = RGB 42 47 60
$TEXT = RGB 243 245 250
$TEXT_SOFT = RGB 197 203 217
$MUTED = RGB 138 147 166
$FAINT = RGB 94 102 120
$ACCENT = RGB 124 108 255
$ACCENT_SOFT = RGB 36 33 74
$ACCENT_BORDER = RGB 70 62 150
$SUCCESS = RGB 61 220 151
$SUCCESS_SOFT = RGB 23 57 44
$HIGH = RGB 255 107 107
$HIGH_SOFT = RGB 58 34 40
$WARN = RGB 255 180 84
$WARN_SOFT = RGB 53 42 27

$FONT = 'Segoe UI'
$FONT_B = 'Segoe UI Semibold'

# ---------------------------- примитивы ----------------------------

function Add-Rect($slide, $l, $t, $w, $h, $fill, $rounded, $lineColor = $null, $lineWeight = 1) {
  if ($rounded) {
    $s = $slide.Shapes.AddShape(5, $l, $t, $w, $h)
    try { $s.Adjustments.Item(1) = 0.08 } catch {}
  } else {
    $s = $slide.Shapes.AddShape(1, $l, $t, $w, $h)
  }
  $s.Fill.Solid()
  $s.Fill.ForeColor.RGB = $fill
  if ($null -ne $lineColor) {
    $s.Line.Visible = -1
    $s.Line.ForeColor.RGB = $lineColor
    $s.Line.Weight = $lineWeight
  } else {
    $s.Line.Visible = 0
  }
  $s.Shadow.Visible = 0
  return $s
}

function Add-Text($slide, $l, $t, $w, $h, $text, $size, $bold, $color, $font = $FONT, $align = 1, $valign = 1) {
  $tb = $slide.Shapes.AddTextbox(1, $l, $t, $w, $h)
  $tf = $tb.TextFrame
  $tf.WordWrap = -1
  $tf.MarginLeft = 0
  $tf.MarginRight = 0
  $tf.MarginTop = 0
  $tf.MarginBottom = 0
  $tf.VerticalAnchor = $valign
  $tr = $tf.TextRange
  $tr.Text = $text
  $tr.Font.Name = $font
  $tr.Font.Size = [single]$size
  if ($bold) { $tr.Font.Bold = -1 } else { $tr.Font.Bold = 0 }
  $tr.Font.Color.RGB = $color
  $tr.ParagraphFormat.Alignment = $align
  return $tb
}

function Add-Bullets($slide, $l, $t, $w, $h, $items, $size, $color, $spaceAfter = 5) {
  $text = ($items -join "`r")
  $tb = Add-Text $slide $l $t $w $h $text $size $false $color $FONT 1
  try { $tb.TextFrame.TextRange.ParagraphFormat.SpaceAfter = $spaceAfter } catch {}
  return $tb
}

function Add-Card($slide, $l, $t, $w, $h, $title, $items, $accent, $bodySize = 13.5, $spaceAfter = 5, $titleSize = 18) {
  [void](Add-Rect $slide $l $t $w $h $PANEL $true $LINE 1)
  [void](Add-Rect $slide $l ($t + 16) 4 ($h - 32) $accent $false)
  [void](Add-Text $slide ($l + 24) ($t + 16) ($w - 44) 30 $title $titleSize $true $TEXT $FONT_B 1)
  if ($items -and $items.Count -gt 0) {
    $lines = @()
    foreach ($it in $items) { $lines += ('•  ' + $it) }
    [void](Add-Bullets $slide ($l + 24) ($t + 54) ($w - 44) ($h - 64) $lines $bodySize $TEXT_SOFT $spaceAfter)
  }
}

function Add-Shot($slide, $file, $l, $t, $w, $border = $LINE) {
  $path = Join-Path $shots $file
  if (-not (Test-Path $path)) { throw "Не найден скриншот: $path" }
  $img = [System.Drawing.Image]::FromFile($path)
  $ratio = $img.Height / $img.Width
  $img.Dispose()
  $h = $w * $ratio
  $pic = $slide.Shapes.AddPicture($path, 0, -1, $l, $t, $w, $h)
  $pic.Line.Visible = -1
  $pic.Line.ForeColor.RGB = $border
  $pic.Line.Weight = 1
  return $pic
}

function Add-Chip($slide, $l, $t, $w, $text, $fill, $fg, $size = 11.5) {
  [void](Add-Rect $slide $l $t $w 30 $fill $true $null 1)
  [void](Add-Text $slide $l ($t + 5) $w 20 $text $size $true $fg $FONT_B 2)
}

function Add-Stat($slide, $l, $t, $w, $h, $value, $label, $accent, $valueSize = 26) {
  [void](Add-Rect $slide $l $t $w $h $PANEL $true $LINE 1)
  [void](Add-Rect $slide $l ($t + 16) 3 52 $accent $false)
  [void](Add-Text $slide ($l + 18) ($t + 20) ($w - 30) 38 $value $valueSize $true $TEXT $FONT_B 1)
  [void](Add-Text $slide ($l + 18) ($t + 58) ($w - 30) 18 $label 11.5 $false $MUTED $FONT 1)
}

function Set-Notes($slide, $text) {
  try {
    foreach ($ph in $slide.NotesPage.Shapes.Placeholders) {
      if ($ph.PlaceholderFormat.Type -eq 2) {
        $ph.TextFrame.TextRange.Text = $text
        break
      }
    }
  } catch { Log "notes failed: $($_.Exception.Message)" }
}

$script:slideNum = 0
$script:footer = 'InfoNote — дела с напоминаниями и заметки · Android + Windows'

function New-Slide($pres, $kicker, $title) {
  $script:slideNum++
  $slide = $pres.Slides.Add($script:slideNum, 12)
  $slide.FollowMasterBackground = 0
  $slide.Background.Fill.Solid()
  $slide.Background.Fill.ForeColor.RGB = $BG

  # декоративное кольцо справа сверху
  $ring = $slide.Shapes.AddShape(9, 790, -115, 270, 270)
  $ring.Fill.Visible = 0
  $ring.Line.Visible = -1
  $ring.Line.ForeColor.RGB = $PANEL2
  $ring.Line.Weight = 24
  $ring.Shadow.Visible = 0

  [void](Add-Rect $slide 50 42 26 3 $ACCENT $false)
  [void](Add-Text $slide 86 32 780 20 ($kicker.ToUpper()) 11.5 $true $ACCENT $FONT_B 1)
  [void](Add-Text $slide 50 60 860 44 $title 28 $true $TEXT $FONT_B 1)

  [void](Add-Text $slide 50 508 640 18 $script:footer 9.5 $false $FAINT $FONT 1)
  [void](Add-Text $slide 830 508 80 18 ("{0:D2}" -f $script:slideNum) 10 $true $MUTED $FONT_B 3)
  return $slide
}

# ============================================================
#  ЗАПУСК POWERPOINT
# ============================================================
$ppt = $null
$pres = $null
try {
  Log 'create powerpoint'
  $ppt = New-Object -ComObject PowerPoint.Application
  try { $ppt.Visible = -1 } catch {}
  $pres = $ppt.Presentations.Add()
  $pres.PageSetup.SlideWidth = 960
  $pres.PageSetup.SlideHeight = 540
  Log 'presentation created'

  # ---------------------------- СЛАЙД 1: ТИТУЛЬНЫЙ ----------------------------
  Log 'slide 1'
  $script:slideNum = 1
  $s = $pres.Slides.Add(1, 12)
  $s.FollowMasterBackground = 0
  $s.Background.Fill.Solid()
  $s.Background.Fill.ForeColor.RGB = $BG

  $ring = $s.Shapes.AddShape(9, 560, 30, 430, 430)
  $ring.Fill.Visible = 0
  $ring.Line.Visible = -1
  $ring.Line.ForeColor.RGB = $PANEL2
  $ring.Line.Weight = 26
  $ring.Shadow.Visible = 0

  # карточка с экраном приложения справа
  [void](Add-Rect $s 648 34 262 472 $PANEL $true $LINE 1)
  [void](Add-Shot $s '01-tasks.png' 664 50 230 $LINE)

  [void](Add-Text $s 56 64 560 22 'ИТОГОВЫЙ ПРОЕКТ · «ПРОЕКТНАЯ ДЕЯТЕЛЬНОСТЬ»' 11.5 $true $ACCENT $FONT_B 1)
  [void](Add-Text $s 52 88 580 82 'InfoNote' 62 $true $TEXT $FONT_B 1)
  [void](Add-Text $s 56 180 560 62 "Дела с напоминаниями и заметки`rдля Android и Windows" 20 $false $TEXT_SOFT $FONT 1)
  [void](Add-Rect $s 56 262 84 4 $ACCENT $false)
  [void](Add-Text $s 56 282 560 54 'Кроссплатформенное приложение: чекбоксы, важность, напоминания, автоперенос незавершённых дел на завтра и заметки. Работает офлайн — на телефоне и ПК.' 14 $false $MUTED $FONT 1)
  Add-Chip $s 56 358 92 'Android' $PANEL2 $TEXT_SOFT
  Add-Chip $s 158 358 92 'Windows' $PANEL2 $TEXT_SOFT
  Add-Chip $s 260 358 118 '.NET MAUI' $ACCENT_SOFT $ACCENT
  [void](Add-Text $s 56 424 560 26 'Выполнили: Самарин Д.С., Гольцев Н.А., Бабушкин А.А. · гр. ИС25/1' 12.5 $true $TEXT $FONT_B 1)
  [void](Add-Text $s 56 454 560 22 'ННГАСУ · Нижний Новгород · 2026' 12.5 $false $MUTED $FONT 1)
  Set-Notes $s '0:00–0:08. Здравствуйте! Мы — команда проекта InfoNote: Самарин, Гольцев и Бабушкин. Наше приложение — дела с напоминаниями и заметки для Android и Windows.'

  # ---------------------------- СЛАЙД 2: ПРОБЛЕМА ----------------------------
  Log 'slide 2'
  $s = New-Slide $pres 'Постановка проблемы' 'Проблема: записал — и забыл'
  [void](Add-Rect $s 50 132 860 92 $PANEL $true $LINE 1)
  [void](Add-Rect $s 50 148 4 60 $HIGH $false)
  [void](Add-Text $s 76 146 810 30 'Учебные дела и заметки теряются' 20 $true $TEXT $FONT_B 1)
  [void](Add-Text $s 76 180 810 24 'Лекции, дедлайны и конспекты живут в разных местах — нужное не найти, а важное забывается.' 13.5 $false $TEXT_SOFT $FONT 1)

  $causes = @(
    @('Записываем', 'Заметки и списки — в разных приложениях, в телефоне и на бумаге', $ACCENT),
    @('Забываем', 'Обычные заметки не напоминают о себе и не возвращают к делам', $WARN),
    @('Зависим от облака', 'Онлайн-сервисы требуют интернет, аккаунт и не всегда безопасны', $HIGH)
  )
  $cx = 50
  foreach ($c in $causes) {
    [void](Add-Rect $s $cx 246 272 146 $PANEL $true $LINE 1)
    [void](Add-Rect $s ($cx + 22) 268 34 4 $c[2] $false)
    [void](Add-Text $s ($cx + 22) 284 228 28 $c[0] 17 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($cx + 22) 320 228 60 $c[1] 13 $false $TEXT_SOFT $FONT 1)
    $cx += 294
  }
  [void](Add-Rect $s 50 420 860 50 $PANEL2 $true $null 1)
  [void](Add-Text $s 66 434 828 24 'Нужен простой инструмент, который хранит дела и заметки рядом — и сам напоминает о них.' 14 $true $TEXT $FONT_B 2)
  Set-Notes $s '0:08–0:22. Проблема знакома каждому студенту: мы записываем дела и конспекты в разные места, а потом забываем о них. Обычные заметки не напоминают о себе, а облачные сервисы требуют интернет и аккаунт.'

  # ---------------------------- СЛАЙД 3: ЦЕЛЕВАЯ АУДИТОРИЯ ----------------------------
  Log 'slide 3'
  $s = New-Slide $pres 'Целевая аудитория' 'Кому это нужно'
  $aud = @(
    @('01', 'Студенты вузов', 'в первую очередь ИТ-направлений', 'Конспекты, дедлайны и проекты. Нужны быстрые заметки, напоминания и чтобы ничего не терялось.', $ACCENT),
    @('02', 'Преподаватели и научные сотрудники', 'быстрый доступ к записям', 'Рабочие заметки, поручения и поиск по тексту — без сложных систем.', $SUCCESS),
    @('03', 'Школьники старших классов', 'подготовка к экзаменам', 'Списки тем и дел, напоминания о занятиях и автоперенос того, что не успел.', $WARN)
  )
  $ax = 50
  foreach ($a in $aud) {
    [void](Add-Rect $s $ax 136 272 288 $PANEL $true $LINE 1)
    [void](Add-Rect $s ($ax + 22) 158 3 30 $a[4] $false)
    [void](Add-Text $s ($ax + 36) 158 80 30 $a[0] 22 $true $a[4] $FONT_B 1)
    [void](Add-Text $s ($ax + 22) 204 228 52 $a[1] 18 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($ax + 22) 262 228 20 $a[2] 11.5 $true $a[4] $FONT_B 1)
    [void](Add-Text $s ($ax + 22) 292 228 108 $a[3] 13 $false $TEXT_SOFT $FONT 1)
    $ax += 294
  }
  [void](Add-Text $s 50 444 860 24 'Главная аудитория — студенты: приложение уже проверено на реальном телефоне.' 13.5 $false $MUTED $FONT 2)
  Set-Notes $s '0:22–0:30. Целевая аудитория: студенты вузов, в первую очередь ИТ-направлений; преподаватели и научные сотрудники; школьники старших классов, которые готовятся к экзаменам.'

  # ---------------------------- СЛАЙД 4: ЦЕЛЬ И ЗАДАЧИ ----------------------------
  Log 'slide 4'
  $s = New-Slide $pres 'Цель и задачи' 'Цель и задачи проекта'
  [void](Add-Rect $s 50 132 860 98 $PANEL $true $LINE 1)
  [void](Add-Rect $s 50 148 4 66 $ACCENT $false)
  [void](Add-Text $s 76 144 810 18 'ЦЕЛЬ' 10.5 $true $ACCENT $FONT_B 1)
  [void](Add-Text $s 76 166 810 58 'Создать лёгкое офлайн-приложение для дел и заметок на Android и Windows, которое напоминает о делах и переносит незавершённое на завтра.' 16 $true $TEXT $FONT_B 1)

  $tasks = @(
    @('01', 'Изучить аналоги и спроектировать архитектуру'),
    @('02', 'Реализовать дела: чекбоксы, важность, переносы'),
    @('03', 'Добавить напоминания на Android и Windows'),
    @('04', 'Сделать заметки: поиск, закрепление, автосохранение'),
    @('05', 'Проверить приложение на ПК и на телефоне')
  )
  $tx = 50
  foreach ($t in $tasks) {
    [void](Add-Rect $s $tx 252 162 178 $PANEL $true $LINE 1)
    [void](Add-Rect $s ($tx + 18) 270 34 3 $ACCENT $false)
    [void](Add-Text $s ($tx + 18) 280 126 30 $t[0] 21 $true $ACCENT $FONT_B 1)
    [void](Add-Text $s ($tx + 18) 320 128 96 $t[1] 12.5 $false $TEXT_SOFT $FONT 1)
    $tx += 174
  }
  [void](Add-Text $s 50 452 860 24 'Итог: от идеи до готового приложения и проверки на реальном устройстве.' 13 $false $MUTED $FONT 2)
  Set-Notes $s '0:30–0:45. Цель — создать лёгкое офлайн-приложение для дел и заметок на Android и Windows, которое напоминает и переносит незавершённые дела. Задачи: изучить аналоги, спроектировать архитектуру, реализовать дела и напоминания, сделать заметки и проверить всё на ПК и телефоне.'

  # ---------------------------- СЛАЙД 5: ЧТО СДЕЛАНО ----------------------------
  Log 'slide 5'
  $s = New-Slide $pres 'Что сделано' 'InfoNote: дела и заметки в одном приложении'
  Add-Card $s 50 132 560 160 'Дела' @(
    'Чекбоксы и важность: низкая, обычная, важная',
    'Напоминания на выбранное время',
    'Автоперенос незавершённых дел на завтра'
  ) $ACCENT 13.5 4 17
  Add-Card $s 50 304 560 160 'Заметки' @(
    'Автосохранение прямо при вводе',
    'Поиск по заголовку и тексту',
    'Закрепление важных заметок сверху'
  ) $SUCCESS 13.5 4 17
  [void](Add-Shot $s '01-tasks.png' 660 126 190 $LINE)
  [void](Add-Text $s 600 472 310 24 'Офлайн · JSON на устройстве · экспорт и импорт' 11.5 $false $MUTED $FONT 2)
  Set-Notes $s '0:45–1:02. Что сделано: приложение InfoNote. В делах — чекбоксы, важность, напоминания и автоперенос незавершённых дел. В заметках — автосохранение, поиск и закрепление. Всё работает офлайн, данные хранятся только на устройстве.'

  # ---------------------------- СЛАЙД 6: АВТОПЕРЕНОС ----------------------------
  Log 'slide 6'
  $s = New-Slide $pres 'Как это работает' 'Не успел — дело переедет на завтра'
  $steps = @(
    @('24 ДЕКАБРЯ', 'Дело запланировано', '«Сдать отчёт» — не выполнено', $MUTED),
    @('НОВЫЙ ДЕНЬ', 'Наступило 26 декабря', 'При запуске, возврате в приложение или смене дня', $WARN),
    @('АВТОМАТИЧЕСКИ', 'Дело переехало на сегодня', 'На карточке: «перенесено с 24 дек · 2‑й день»', $ACCENT)
  )
  $sx = 50
  foreach ($st in $steps) {
    [void](Add-Rect $s $sx 140 262 142 $PANEL $true $LINE 1)
    [void](Add-Rect $s $sx 156 3 104 $st[3] $false)
    [void](Add-Text $s ($sx + 20) 150 228 18 $st[0] 10.5 $true $st[3] $FONT_B 1)
    [void](Add-Text $s ($sx + 20) 176 228 26 $st[1] 17 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($sx + 20) 208 226 62 $st[2] 12.5 $false $TEXT_SOFT $FONT 1)
    $sx += 299
  }
  [void](Add-Text $s 316 184 30 30 '→' 24 $true $ACCENT $FONT_B 2)
  [void](Add-Text $s 615 184 30 30 '→' 24 $true $ACCENT $FONT_B 2)

  [void](Add-Rect $s 50 318 860 100 $PANEL $true $LINE 1)
  [void](Add-Rect $s 50 334 4 68 $ACCENT $false)
  [void](Add-Text $s 76 334 810 28 'Дела копятся, пока не выполнены' 17 $true $TEXT $FONT_B 1)
  [void](Add-Text $s 76 368 810 44 'Исходная дата и число переносов сохраняются, напоминание переезжает вместе с делом. Перенёс дату вручную — счётчик сбрасывается.' 13 $false $TEXT_SOFT $FONT 1)
  [void](Add-Text $s 50 446 860 24 'Именно это отличает InfoNote от обычных заметок и списков.' 13 $false $MUTED $FONT 2)
  Set-Notes $s '1:02–1:15. Главная механика: если дело не выполнено, оно само переезжает на сегодня — с меткой, с какого числа оно переносится. Исходная дата и счётчик переносов сохраняются, напоминание переезжает вместе с делом. Поэтому дела копятся, пока вы их не выполните.'

  # ---------------------------- СЛАЙД 7: НАПОМИНАНИЯ ----------------------------
  Log 'slide 7'
  $s = New-Slide $pres 'Ключевая функция' 'Напоминания: телефон и компьютер'
  Add-Card $s 50 132 440 176 'Android' @(
    'Точный будильник AlarmManager',
    'Системное уведомление в фоне и при закрытом приложении',
    '«Готово» или «Напомнить через 10 мин»',
    'Восстановление после перезагрузки и обновления'
  ) $SUCCESS 12.5 4 17
  Add-Card $s 50 322 440 146 'Windows' @(
    'Диалог, пока приложение открыто',
    '«Готово» или «Напомнить через 10 мин»',
    'Работает и в свёрнутом окне'
  ) $ACCENT 12.5 5 17
  [void](Add-Text $s 50 480 440 22 'В фоне Android напоминание приходит в назначенную секунду.' 12 $false $MUTED $FONT 1)

  [void](Add-Rect $s 630 36 280 466 $PANEL $true $LINE 1)
  [void](Add-Shot $s 'android-05-notification.png' 682 48 176 $LINE)
  [void](Add-Text $s 646 448 248 40 "Android 16: уведомление в фоне`rпришло ровно в 07:10:00" 10.5 $false $MUTED $FONT 2)
  Set-Notes $s '1:15–1:32. Напоминания: на Android — точное системное уведомление, оно приходит даже в фоне и при закрытом приложении; на Windows — диалог, пока приложение открыто. В обоих случаях можно нажать «Готово» или отложить напоминание на 10 минут.'

  # ---------------------------- СЛАЙД 8: ИНТЕРФЕЙС ----------------------------
  Log 'slide 8'
  $s = New-Slide $pres 'Интерфейс · Windows 10/11 и Android 16' 'Один интерфейс на ПК и телефоне'
  [void](Add-Shot $s '01-tasks.png' 66 118 190 $LINE)
  [void](Add-Text $s 40 466 242 20 'Windows: дела и переносы' 11 $false $MUTED $FONT 2)
  [void](Add-Shot $s '04-reminder.png' 282 118 190 $LINE)
  [void](Add-Text $s 256 466 242 20 'Windows: напоминание' 11 $false $MUTED $FONT 2)
  [void](Add-Shot $s 'android-01-tasks.png' 498 118 153.2 $LINE)
  [void](Add-Text $s 478 466 194 20 'Android: дела' 11 $false $MUTED $FONT 2)
  [void](Add-Shot $s 'android-04-settings.png' 668 118 153.2 $LINE)
  [void](Add-Text $s 648 466 194 20 'Android: настройки' 11 $false $MUTED $FONT 2)
  Set-Notes $s '1:32–1:40. Интерфейс одинаковый на компьютере и телефоне: тёмная тема, три вкладки — дела, заметки и настройки. На Android приложение проверено на реальном устройстве.'

  # ---------------------------- СЛАЙД 9: КОМАНДА ----------------------------
  Log 'slide 9'
  $s = New-Slide $pres 'Команда проекта' 'Команда'
  $team = @(
    @('ГН', 'Гольцев Н.А.', 'Тимлид · Backend-разработчик', 'Логика на C#, архитектура приложения, файловая система и JSON', $ACCENT),
    @('БА', 'Бабушкин А.А.', 'Backend-разработчик · тестирование', 'Бизнес-логика, отладка и тестирование приложения', $SUCCESS),
    @('СД', 'Самарин Д.С.', 'Фронтенд-разработчик', 'Интерфейс на C# (MAUI), дизайн интерфейса, тестирование', $WARN)
  )
  $mx = 50
  foreach ($m in $team) {
    [void](Add-Rect $s $mx 136 272 226 $PANEL $true $LINE 1)
    [void](Add-Rect $s $mx 152 3 42 $m[4] $false)
    $badge = $s.Shapes.AddShape(9, ($mx + 22), 166, 46, 46)
    $badge.Fill.Solid(); $badge.Fill.ForeColor.RGB = $PANEL2; $badge.Line.Visible = 0; $badge.Shadow.Visible = 0
    [void](Add-Text $s ($mx + 22) 177 46 24 $m[0] 14 $true $m[4] $FONT_B 2)
    [void](Add-Text $s ($mx + 22) 226 228 28 $m[1] 18 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($mx + 22) 258 228 22 $m[2] 12 $true $m[4] $FONT_B 1)
    [void](Add-Text $s ($mx + 22) 288 228 58 $m[3] 12.5 $false $TEXT_SOFT $FONT 1)
    $mx += 294
  }
  [void](Add-Rect $s 50 388 860 50 $PANEL2 $true $null 1)
  [void](Add-Text $s 66 402 828 24 'Наставник: Тарасенкова Юлия Дмитриевна — консультации по проектной деятельности' 13 $true $TEXT_SOFT $FONT_B 2)
  [void](Add-Text $s 50 456 860 24 'Backend, тестирование и интерфейс — каждый отвечает за свои задачи календарного плана.' 12.5 $false $MUTED $FONT 2)
  Set-Notes $s '1:40–1:50. Команда: Гольцев Н.А. — тимлид и backend-разработчик; Бабушкин А.А. — backend-разработчик и тестирование; Самарин Д.С. — фронтенд-разработчик. Наставник — Тарасенкова Юлия Дмитриевна.'

  # ---------------------------- СЛАЙД 10: КАЛЕНДАРНЫЙ ПЛАН ----------------------------
  Log 'slide 10'
  $s = New-Slide $pres 'Календарный план' 'Календарный план: 5–28 ноября 2026'
  $plan = @(
    @('05.11.2026', 'Анализ предметной области и архитектура', 'Самарин Д. С.'),
    @('12.11.2026', 'Ядро приложения и хранение данных', 'Гольцев Н. А.'),
    @('17.11.2026', 'Графический интерфейс (UI/UX)', 'Самарин Д. С.'),
    @('23.11.2026', 'Бизнес-логика приложения', 'Самарин Д. С.'),
    @('28.11.2026', 'Тестирование и подготовка к защите', 'Бабушкин А. А.')
  )
  $px = 50
  $pn = 1
  foreach ($p in $plan) {
    [void](Add-Rect $s $px 148 162 234 $PANEL $true $LINE 1)
    [void](Add-Rect $s ($px + 18) 166 30 3 $ACCENT $false)
    [void](Add-Text $s ($px + 18) 176 128 20 $p[0] 11.5 $true $ACCENT $FONT_B 1)
    [void](Add-Text $s ($px + 18) 202 128 20 ("0$pn") 13 $true $FAINT $FONT_B 1)
    [void](Add-Text $s ($px + 18) 230 128 86 $p[1] 14 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($px + 18) 326 128 18 'Ответственный' 9.5 $false $FAINT $FONT 1)
    [void](Add-Text $s ($px + 18) 344 128 22 $p[2] 12 $true $TEXT_SOFT $FONT_B 1)
    $px += 174
    $pn++
  }
  [void](Add-Rect $s 50 412 860 50 $PANEL2 $true $null 1)
  [void](Add-Text $s 66 426 828 24 'Все задачи календарного плана выполнены — от анализа до подготовки к защите.' 13.5 $true $TEXT $FONT_B 2)
  Set-Notes $s '1:50–2:00. Календарный план: с 5 по 28 ноября мы прошли путь от анализа и архитектуры до тестирования и подготовки к защите. За ядро и хранение отвечал Гольцев, за интерфейс и бизнес-логику — Самарин, за тестирование — Бабушкин. Все задачи выполнены.'

  # ---------------------------- СЛАЙД 11: РЕЗУЛЬТАТЫ ----------------------------
  Log 'slide 11'
  $s = New-Slide $pres 'Результаты' 'Результаты проекта'
  Add-Stat $s 50 132 200 84 '32 / 32' 'юнит-теста пройдено' $ACCENT
  Add-Stat $s 270 132 200 84 '2' 'платформы: Android и Windows' $SUCCESS
  Add-Stat $s 490 132 200 84 '27,4 МБ' 'готовый APK (Release)' $WARN
  Add-Stat $s 710 132 200 84 '0' 'падений в логах' $HIGH
  Add-Card $s 50 236 420 244 'Что получилось' @(
    'Готовое приложение: Android APK и Windows-сборка',
    'Дела: чекбоксы, важность, напоминания, автоперенос',
    'Заметки: поиск, закрепление, автосохранение',
    'Экспорт и импорт резервной копии (JSON)',
    'Работает офлайн, данные — только на устройстве'
  ) $ACCENT 11.5 4 17
  Add-Card $s 490 236 420 244 'Проверено на реальном телефоне' @(
    'Motorola Edge 50 Fusion, Android 16',
    'Напоминания в фоне: 06:58:39, 07:05:00, 07:10:00, 07:15:00',
    'Нажатие на уведомление открывает приложение без дубля',
    'Переустановка сохранила данные и перепланировала будильник',
    'Windows-версия проверена на ПК: дела, переносы, экспорт'
  ) $SUCCESS 11.5 3 17
  Set-Notes $s '2:00–2:14. Результаты: 32 из 32 тестов, готовые сборки для Android и Windows. Приложение проверено на реальном телефоне Motorola Edge 50 Fusion на Android 16: напоминания в фоне приходили ровно в назначенное время, нажатие на уведомление открывает приложение, а переустановка сохраняет данные.'

  # ---------------------------- СЛАЙД 12: ПРОВЕРКА НА ПК ----------------------------
  Log 'slide 12'
  $s = New-Slide $pres 'Проверка на ПК · Windows 11 x64, Release-сборка' 'Проверка на ПК: 8 сценариев'
  [void](Add-Shot $s 'pc-01-tasks.png' 107 118 167 $LINE)
  [void](Add-Text $s 95 424 191 20 'Дела: перенос и напоминание' 10.5 $false $MUTED $FONT 2)
  [void](Add-Shot $s 'pc-02-reminder.png' 300 118 167 $LINE)
  [void](Add-Text $s 288 424 191 20 'Напоминание: «Готово»' 10.5 $false $MUTED $FONT 2)
  [void](Add-Shot $s 'pc-03-export.png' 493 118 167 $LINE)
  [void](Add-Text $s 481 424 191 20 'Экспорт копии в JSON' 10.5 $false $MUTED $FONT 2)
  [void](Add-Shot $s 'pc-04-notes.png' 686 118 167 $LINE)
  [void](Add-Text $s 674 424 191 20 'Заметки: закрепление' 10.5 $false $MUTED $FONT 2)
  [void](Add-Rect $s 50 456 860 38 $PANEL2 $true $null 1)
  [void](Add-Text $s 62 465 836 20 '8 из 8 сценариев пройдено · напоминание появилось через 7,5 с (таймер — раз в 10 с)' 12.5 $true $TEXT $FONT_B 2)
  Set-Notes $s '2:14–2:30. Отдельно проверили Windows-версию: запуск Release-сборки, добавление и редактирование дел, чекбоксы, автоперенос просроченных дел, напоминание с кнопкой «Готово», заметка с автосохранением и закреплением, экспорт резервной копии в JSON. Напоминание на ПК появляется в течение 10 секунд после назначенного времени — таймер проверяет его раз в 10 секунд.'
  # ---------------------------- СЛАЙД 13: ПАРТНЁРЫ И РЕСУРСЫ ----------------------------
  Log 'slide 12'
  $s = New-Slide $pres 'Партнёры и ресурсы' 'Партнёры и ресурсы проекта'
  Add-Card $s 50 136 420 256 'Партнёр проекта' @(
    'Кафедра истории, философии, педагогики и психологии ННГАСУ',
    'Дисциплина «Проектная деятельность»',
    'Информационная и методическая поддержка',
    'Консультации по оформлению и оценка результатов'
  ) $ACCENT 13 6
  Add-Card $s 490 136 420 256 'Ресурсы' @(
    'Персональные ноутбуки участников проекта',
    'Visual Studio Community — бесплатная среда разработки',
    'Доступ к интернету для изучения документации',
    'Открытый исходный код проекта'
  ) $SUCCESS 13 6
  [void](Add-Rect $s 50 412 860 50 $PANEL2 $true $null 1)
  [void](Add-Text $s 66 426 828 24 'Код и материалы проекта: github.com/denil543/InfoNote' 13 $true $TEXT_SOFT $FONT_B 2)
  Set-Notes $s '2:30–2:40. Партнёр проекта — кафедра истории, философии, педагогики и психологии ННГАСУ: это методическая поддержка, консультации и оценка результатов. Ресурсы — собственные ноутбуки, бесплатная Visual Studio Community и интернет для документации.'

  # ---------------------------- СЛАЙД 14: ВЫВОД ----------------------------
  Log 'slide 13'
  $s = New-Slide $pres 'Вывод' 'Цель достигнута'
  [void](Add-Rect $s 50 132 860 92 $PANEL $true $LINE 1)
  [void](Add-Rect $s 50 148 4 60 $ACCENT $false)
  [void](Add-Text $s 76 148 810 62 'InfoNote объединяет дела с напоминаниями и заметки в одном офлайн-приложении для Android и Windows. Проблема «записал — и забыл» решена.' 17 $true $TEXT $FONT_B 1)

  $out = @(
    @('Дела не теряются', 'Напоминания и автоперенос на завтра помогают довести дело до конца', $ACCENT),
    @('Проверено на практике', '32 теста, реальный Android 16 и Windows-версия на ПК', $SUCCESS),
    @('Готово к развитию', 'Синхронизация, версия для iOS и повторяющиеся дела', $WARN)
  )
  $ox = 50
  foreach ($o in $out) {
    [void](Add-Rect $s $ox 248 272 112 $PANEL $true $LINE 1)
    [void](Add-Rect $s ($ox + 20) 266 30 3 $o[2] $false)
    [void](Add-Text $s ($ox + 20) 280 232 24 $o[0] 15.5 $true $TEXT $FONT_B 1)
    [void](Add-Text $s ($ox + 20) 310 232 42 $o[1] 12.5 $false $TEXT_SOFT $FONT 1)
    $ox += 294
  }
  [void](Add-Text $s 0 396 960 52 'Спасибо за внимание!' 34 $true $TEXT $FONT_B 2)
  [void](Add-Text $s 0 456 960 22 'Самарин Д.С. · Гольцев Н.А. · Бабушкин А.А. · группа ИС25/1 · ННГАСУ, 2026' 11.5 $false $FAINT $FONT 2)
  Set-Notes $s '2:40–2:55. Вывод: цель достигнута — дела и заметки больше не теряются, приложение работает офлайн на Android и Windows и проверено на реальном телефоне. Спасибо за внимание! Готовы ответить на вопросы.'

  # ---------------------------- СОХРАНЕНИЕ ----------------------------
  Log 'save'
  if (Test-Path $outPptx) { Remove-Item $outPptx -Force }
  if (Test-Path $outPdf) { Remove-Item $outPdf -Force }
  $pres.SaveAs($outPptx)
  Log "saved $outPptx"
  try {
    $pres.SaveCopyAs($outPdf, 32)
    Log "saved $outPdf"
  } catch { Log "pdf export failed: $($_.Exception.Message)" }
  if (Test-Path $exportDir) { Remove-Item $exportDir -Recurse -Force }
  New-Item -ItemType Directory -Force -Path $exportDir | Out-Null
  try {
    $pres.Export($exportDir, 'PNG', 1280, 720)
    Log 'exported png'
  } catch { Log "export png failed: $($_.Exception.Message)" }
  $count = $pres.Slides.Count
  $pres.Close()
  $pres = $null
  $ppt.Quit()
  $ppt = $null
  Start-Sleep -Milliseconds 500
  Log "done slides=$count pptx=$(Test-Path $outPptx)"
  "OK slides=$count pptx=$outPptx pdf=$(Test-Path $outPdf) preview=$exportDir"
} catch {
  Log "ERR: $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)"
  throw
} finally {
  if ($pres) { try { $pres.Close() } catch {} }
  if ($ppt) { try { $ppt.Quit() } catch {} }
}
