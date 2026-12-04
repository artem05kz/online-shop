// Плашка о куки (Views/Shared/_CookieBar.cshtml): «Понятно» запоминает выбор на год и убирает плашку.
(function () {
    'use strict';
    var bar = document.querySelector('[data-cookie-bar]');
    if (!bar) return;
    var button = bar.querySelector('[data-cookie-ok]');
    button.addEventListener('click', function () {
        var secure = location.protocol === 'https:' ? '; Secure' : '';
        document.cookie = bar.getAttribute('data-cookie-bar') + '=1; Max-Age=31536000; Path=/; SameSite=Lax' + secure;
        bar.remove();
    });
})();
