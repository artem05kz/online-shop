// Общее поведение форм вместо атрибутов onsubmit/onchange в разметке: такие атрибуты запрещает
// Content-Security-Policy, потому что ими же пользуются вставленные злоумышленником скрипты.
//   data-confirm="Удалить?"  у формы: спросить подтверждение перед отправкой;
//   data-autosubmit          у поля: отправить форму сразу после выбора значения.
//   data-confirm-change="Дать роль «{value}»?" у списка с data-autosubmit: спросить перед отправкой,
//                            {value} заменяется выбранным пунктом; «Отмена» возвращает прежний выбор (26.11).
(function () {
    document.addEventListener('submit', function (event) {
        var form = event.target;
        var question = form.getAttribute && form.getAttribute('data-confirm');
        if (question && !window.confirm(question)) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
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
        btn.setAttribute('aria-label', 'Показать пароль');
        btn.innerHTML = svg(eye);
        btn.addEventListener('click', function () {
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.innerHTML = svg(show ? eyeOff : eye);
            btn.setAttribute('aria-label', show ? 'Скрыть пароль' : 'Показать пароль');
            input.focus();
        });
        wrap.appendChild(btn);
    });
})();
