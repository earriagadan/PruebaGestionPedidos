// El servidor envía las fechas en UTC; el navegador conoce la zona horaria del usuario y las convierte.
// Usa el mismo formato que la vista Blazor. Sin JavaScript se mantiene la fecha UTC.
for (const elemento of document.querySelectorAll('time[datetime]')) {
    const fecha = new Date(elemento.dateTime);
    const minutos = String(fecha.getMinutes()).padStart(2, '0');
    elemento.textContent =
        `${fecha.getDate()}/${fecha.getMonth() + 1}/${fecha.getFullYear()} ${fecha.getHours()}:${minutos}`;
}
