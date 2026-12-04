// Общее поведение форм вместо атрибутов onsubmit/onchange в разметке: такие атрибуты запрещает
// Content-Security-Policy, потому что ими же пользуются вставленные злоумышленником скрипты.
//   data-confirm="Удалить?"  у формы: спросить подтверждение перед отправкой;
//   data-autosubmit          у поля: отправить форму сразу после выбора значения.
//   data-confirm-change="Дать роль «{value}»?" у списка с data-autosubmit: спросить перед отправкой,
//                            {value} заменяется выбранным пунктом; «Отмена» возвращает прежний выбор (26.11).
// Обязательные поля (01.12.2026, просьба пользователя). Раньше их проверял только сервер: страница перезагружалась
// и открывалась сверху, а подсказка «Обязательное поле.» оставалась где-то ниже. Теперь на всех формах сайта и панели:
//   1) до отправки: пустое обязательное поле (data-val-required от тегов asp-for) подсвечивается, под ним подсказка,
//      страница плавно прокручивается к первому такому полю и ставит в него курсор; форма не отправляется;
//   2) если ошибку нашёл сервер (неверный телефон, занятое время и т.п.), после загрузки страница сама
//      прокручивается к первому полю с ошибкой или к общему сообщению об ошибке.
(function () {
    var textLike = /^(text|tel|email|password|number|search|url|date|time)$/;

    function isEmpty(field) {
        var value = (field.value || '').trim();
        // У телефона может стоять заготовка «+7 (___)»: пусто, если в нём не больше одной цифры.
        if (field.type === 'tel') return value.replace(/\D/g, '').length <= 1;
        return value.length === 0;
    }

    function messageFor(field) {
        var form = field.form;
        return form && form.querySelector('[data-valmsg-for="' + field.name + '"]');
    }

    function show(field) {
        field.classList.add('input-validation-error');
        field.setAttribute('aria-invalid', 'true');
        var note = messageFor(field);
        if (note) {
            note.textContent = field.getAttribute('data-val-required');
            note.classList.remove('field-validation-valid');
            note.classList.add('field-validation-error');
        }
    }

    function clear(field) {
        if (field.getAttribute('aria-invalid') !== 'true' || isEmpty(field)) return;
        field.classList.remove('input-validation-error');
        field.removeAttribute('aria-invalid');
        var note = messageFor(field);
        if (note && note.textContent === field.getAttribute('data-val-required')) note.textContent = '';
    }

    function focusOn(target) {
        var field = target.matches && target.matches('input, select, textarea') ? target : target.querySelector && target.querySelector('input, select, textarea');
        target.scrollIntoView({ block: 'center', behavior: 'smooth' });
        if (field && !field.disabled && field.type !== 'hidden') field.focus({ preventScroll: true });
    }

    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (!form.querySelectorAll || form.hasAttribute('novalidate-site')) return;
        var first = null;
        form.querySelectorAll('[data-val-required]').forEach(function (field) {
            var kind = field.tagName === 'INPUT' ? field.type : field.tagName.toLowerCase();
            var check = field.tagName === 'TEXTAREA' || field.tagName === 'SELECT' || textLike.test(kind);
            // Скрытые поля (другой способ получения, свёрнутый блок) не проверяем: их и не видно.
            if (!check || field.disabled || field.offsetParent === null) return;
            if (isEmpty(field)) {
                show(field);
                if (!first) first = field;
            }
        });
        if (first) {
            event.preventDefault();
            event.stopImmediatePropagation();
            focusOn(first);
        }
    }, true);

    document.addEventListener('input', function (event) {
        if (event.target.hasAttribute && event.target.hasAttribute('data-val-required')) clear(event.target);
    });

    // Ошибку нашёл сервер: показываем её, а не верх страницы.
    function revealServerError() {
        if (location.hash) return;
        var target = document.querySelector('main .input-validation-error, main .field-validation-error:not(:empty), main .validation-summary-errors')
            || document.querySelector('.input-validation-error, .field-validation-error:not(:empty), .validation-summary-errors');
        if (!target) return;
        if (target.classList.contains('field-validation-error')) {
            var row = target.closest('.form-row');
            var input = row && row.querySelector('input, select, textarea');
            if (input) target = input;
        }
        focusOn(target);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', revealServerError);
    else revealServerError();
})();

//   На витрине (body.storefront, 01.12.2026) вместо окна браузера своё окно в стиле сайта: на телефоне снизу экрана,
//   на компьютере по центру. Необязательно: data-confirm-text (пояснение), data-confirm-yes и data-confirm-no (кнопки).
//   В панели управления остаётся стандартное окно браузера.
(function () {
    function ask(form, question, onYes) {
        var dialog = document.createElement('dialog');
        dialog.className = 'confirm-sheet';
        dialog.setAttribute('aria-labelledby', 'confirm-sheet-title');
        var box = document.createElement('div');
        box.className = 'confirm-sheet-box';
        var title = document.createElement('p');
        title.className = 'confirm-sheet-title';
        title.id = 'confirm-sheet-title';
        title.textContent = question;
        box.appendChild(title);
        var text = form.getAttribute('data-confirm-text');
        if (text) {
            var p = document.createElement('p');
            p.className = 'confirm-sheet-text';
            p.textContent = text;
            box.appendChild(p);
        }
        var actions = document.createElement('div');
        actions.className = 'confirm-sheet-actions';
        var yes = document.createElement('button');
        yes.type = 'button';
        yes.className = 'btn confirm-sheet-yes';
        yes.textContent = form.getAttribute('data-confirm-yes') || L('Да');
        var no = document.createElement('button');
        no.type = 'button';
        no.className = 'btn btn-outline confirm-sheet-no';
        no.textContent = form.getAttribute('data-confirm-no') || L('Отмена');
        actions.appendChild(yes);
        actions.appendChild(no);
        box.appendChild(actions);
        dialog.appendChild(box);
        document.body.appendChild(dialog);

        var close = function () { dialog.close(); };
        no.addEventListener('click', close);
        // Нажатие на затемнённый фон вокруг окна тоже закрывает его.
        dialog.addEventListener('click', function (e) { if (e.target === dialog) close(); });
        dialog.addEventListener('close', function () { dialog.remove(); });
        yes.addEventListener('click', function () {
            yes.disabled = true;
            close();
            onYes();
        });
        dialog.showModal();
        // Фокус на «Отмена»: случайное нажатие Enter ничего не отменит.
        no.focus();
    }

    document.addEventListener('submit', function (event) {
        var form = event.target;
        var question = form.getAttribute && form.getAttribute('data-confirm');
        if (!question) return;
        var own = document.body.classList.contains('storefront') && typeof HTMLDialogElement === 'function';
        if (!own) {
            if (!window.confirm(question)) {
                event.preventDefault();
                event.stopImmediatePropagation();
            }
            return;
        }
        event.preventDefault();
        event.stopImmediatePropagation();
        // form.submit() не вызывает событие submit снова, поэтому окно второй раз не появится.
        ask(form, question, function () { form.submit(); });
    }, true);

    document.addEventListener('change', function (event) {
        var field = event.target;
        if (field.hasAttribute && field.hasAttribute('data-autosubmit') && field.form) {
            var ask = field.getAttribute('data-confirm-change');
            if (ask && field.options) {
                var chosen = field.options[field.selectedIndex];
                if (!window.confirm(ask.replace('{value}', chosen ? chosen.text : ''))) {
                    for (var i = 0; i < field.options.length; i++) {
                        field.options[i].selected = field.options[i].defaultSelected;
                    }
                    return;
                }
            }
            field.form.submit();
        }
    });
})();

// Глазок у поля пароля (просьба заказчицы 28.11.2026): нажатие показывает введённый пароль, ещё одно прячет.
// Значок показывает состояние (01.12.2026, просьба пользователя): пароль скрыт, глаз закрыт; пароль виден, глаз открыт.
// Делается для всех полей пароля на сайте и в панели, разметку страниц менять не нужно.
(function () {
    var eye = '<path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0"/><circle cx="12" cy="12" r="3"/>';
    var eyeOff = '<path d="M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49"/><path d="M14.084 14.158a3 3 0 0 1-4.242-4.242"/><path d="M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143"/><path d="m2 2 20 20"/>';
    function svg(paths) {
        return '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + paths + '</svg>';
    }
    document.querySelectorAll('input[type="password"]').forEach(function (input) {
        var wrap = document.createElement('span');
        wrap.className = 'pw-wrap';
        input.parentNode.insertBefore(wrap, input);
        wrap.appendChild(input);
        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'pw-toggle';
        btn.setAttribute('aria-label', L('Показать пароль'));
        btn.innerHTML = svg(eyeOff);
        btn.addEventListener('click', function () {
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.innerHTML = svg(show ? eye : eyeOff);
            btn.setAttribute('aria-label', L(show ? 'Скрыть пароль' : 'Показать пароль'));
            input.focus();
        });
        wrap.appendChild(btn);
    });
})();
