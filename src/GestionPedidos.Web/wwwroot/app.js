// En Blazor Server el código corre en el servidor: la zona horaria del usuario solo la conoce el navegador.
window.obtenerZonaHoraria = () => Intl.DateTimeFormat().resolvedOptions().timeZone;
