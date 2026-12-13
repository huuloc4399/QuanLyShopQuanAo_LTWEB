// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

document.addEventListener('click', function (event) {
    var btn = event.target.closest('.toggle-password');
    if (!btn) return;

    var targetId = btn.getAttribute('data-target');
    var input = targetId
        ? document.getElementById(targetId)
        : btn.closest('.input-group')?.querySelector('input');

    if (!input) return;

    var icon = btn.querySelector('i');
    var isHidden = input.type === 'password';
    input.type = isHidden ? 'text' : 'password';

    if (icon) {
        icon.classList.toggle('bi-eye', !isHidden);
        icon.classList.toggle('bi-eye-slash', isHidden);
    }

    btn.setAttribute('title', isHidden ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
});
