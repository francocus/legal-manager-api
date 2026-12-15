using System.Text;
using LegalManager.Domain.Entities;
using LegalManager.Domain.Enums;
using LegalManager.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LegalManager.Infrastructure.Persistence
{
    public static class DatabaseSeeder
    {
        public static async Task SeedAsync(IServiceProvider services, bool forceReset = false)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LegalManagerDbContext>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<LegalManagerDbContext>>();

            // Aplicamos migraciones pendientes para que una base nueva (ej. demo Azure SQL) quede lista al iniciar
            await context.Database.MigrateAsync();

            // Verificamos si los usuarios de la seed de prueba ya existen en la base de datos
            var hasDemoLawyer = await context.Set<Lawyer>().AnyAsync(l => l.Email == "abogado@legalmanager.local");
            var hasDemoClient = await context.Set<Client>().AnyAsync(c => c.Email == "cliente@legalmanager.local");
            var hasCantoriDemo = await context.Cases.AnyAsync(c => c.CaseNumber == "EXP-2026-C06");

            // Si falta alguno de los roles de prueba (como ocurre al desplegar sobre una base con datos viejos),
            // o si se solicitó explícitamente, forzamos el reseteo limpio completo.
            if (!hasDemoLawyer || !hasDemoClient || !hasCantoriDemo)
            {
                logger.LogInformation("No se detectaron los usuarios de la seed de prueba o demo Cantori. Forzando reinicialización limpia...");
                forceReset = true;
            }
            else if (!forceReset)
            {
                logger.LogInformation("La base de datos ya contiene los usuarios de la seed de prueba requeridos, ejecutando backfill forense...");
                var backfillSpec = new Dictionary<string, (string Title, string Area, string? Court, string? OpposingParty)>(StringComparer.OrdinalIgnoreCase)
                {
                    ["EXP-2026-C01"] = ("Ramírez, Carlos c/ Obra Social s/ Amparo de Salud", "Salud / Amparos, Civil", "Juzgado Federal N° 2 — Rosario", "Obra Social Provincial"),
                    ["EXP-2026-C02"] = ("Ramírez, Carlos s/ Prescripción Adquisitiva (Cañada de Gómez)", "Civil, Comercial", "Juzgado Civil y Comercial 1ª Nom. — Cañada de Gómez", "Titulares registrales"),
                    ["EXT-2026-003"] = ("Gómez, Laura c/ La Segunda Seguros — Reclamo Tránsito", "Accidentes de Tránsito, Civil", null, "La Segunda Cooperativa de Seguros"),
                    ["EXP-2026-C04"] = ("Ramírez, Carlos c/ Prevención ART s/ Accidente In Itinere", "ART y Accidentes de Trabajo, Laboral", "Comisión Médica N° 7 (SRT) / Juzg. Laboral Rosario", "Prevención ART S.A."),
                    ["EXP-2026-C05"] = ("Gómez, Alberto s/ Sucesión Ab Intestato", "Sucesiones, Civil", "Juzgado Civil y Comercial 7ª Nom. — Rosario", null),
                    ["EXP-2026-C06"] = ("Gómez, Laura c/ Metalúrgica Rosario S.R.L. s/ Despido (TCL)", "Laboral", null, "Metalúrgica Rosario S.R.L.")
                };

                var existingDemoCases = await context.Cases
                    .Where(c => backfillSpec.Keys.Contains(c.CaseNumber))
                    .ToListAsync();

                var changed = false;
                var todayAr = LegalManager.Domain.ValueObjects.ArgentinaClock.Today;

                foreach (var c in existingDemoCases)
                {
                    if (!backfillSpec.TryGetValue(c.CaseNumber, out var spec)) continue;

                    var hasLegacyArea = c.Area.Contains("Consumidor", StringComparison.OrdinalIgnoreCase)
                        || c.Area.Contains("Seguridad Social", StringComparison.OrdinalIgnoreCase)
                        || c.Area.Contains("Contractual", StringComparison.OrdinalIgnoreCase)
                        || (c.CaseNumber == "EXT-2026-003" && c.Area == "Civil")
                        || (c.CaseNumber == "EXP-2026-C05" && c.Area == "Familia, Civil");

                    if (hasLegacyArea && c.Status != CaseStatus.Cerrado)
                    {
                        c.UpdateDetails(spec.Title, spec.Area, c.Description, c.Notes);
                        changed = true;
                    }

                    if ((string.IsNullOrWhiteSpace(c.Court) && spec.Court != null) ||
                        (string.IsNullOrWhiteSpace(c.OpposingParty) && spec.OpposingParty != null))
                    {
                        c.UpdateCantoriMeta(
                            court: string.IsNullOrWhiteSpace(c.Court) ? spec.Court : null,
                            opposingParty: string.IsNullOrWhiteSpace(c.OpposingParty) ? spec.OpposingParty : null);
                        changed = true;
                    }

                    if (c.CaseNumber == "EXP-2026-C04" && c.NextHearingDate.HasValue && c.NextHearingDate.Value < todayAr)
                    {
                        c.UpdateCantoriMeta(nextHearingDate: todayAr.AddDays(2));
                        changed = true;
                    }
                }

                var virtualDemoApps = await context.Appointments
                    .Where(a => a.IsVirtual && (a.Title == "Solicitud de turno" || a.Location == "Cantori Abogados · Zona Rosario (Presencial o a distancia)"))
                    .ToListAsync();

                foreach (var app in virtualDemoApps)
                {
                    app.UpdateDetails(
                        app.Title == "Solicitud de turno" ? "Consulta por accidente — Presupuesto" : app.Title,
                        app.Reason,
                        "Videollamada Google Meet",
                        app.Notes,
                        app.IsVirtual,
                        app.MeetingUrl);
                    changed = true;
                }

                var legacyLawyer = await context.Set<Lawyer>()
                    .FirstOrDefaultAsync(l => l.Email == "abogado@legalmanager.local" && l.FirstName == "Franco");
                if (legacyLawyer != null)
                {
                    legacyLawyer.UpdateDetails("Mateo", "Quiroga", legacyLawyer.Dni, legacyLawyer.Email);
                    legacyLawyer.UpdateSchedule("{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\",\"15:30\",\"17:00\"]}");
                    changed = true;
                }

                var legacyClient = await context.Set<Client>()
                    .FirstOrDefaultAsync(c => c.Email == "cliente@legalmanager.local" && c.FirstName == "Agustín");
                if (legacyClient != null)
                {
                    legacyClient.UpdateDetails("Nicolás", "Pereyra", legacyClient.Dni, legacyClient.Email);
                    changed = true;
                }

                if (changed)
                    await context.SaveChangesAsync();

                return;
            }

            if (forceReset)
            {
                logger.LogInformation("Vaciando base de datos para reinicialización limpia...");
                await context.Database.ExecuteSqlRawAsync(@"
                    SET QUOTED_IDENTIFIER ON;
                    SET ANSI_NULLS ON;
                    DELETE FROM Documents;
                    DELETE FROM Appointments;
                    DELETE FROM CaseLawyer;
                    DELETE FROM Cases;
                    DELETE FROM Clients;
                    DELETE FROM Lawyers;
                    DELETE FROM Admins;");
            }

            logger.LogInformation("Iniciando seed de datos de prueba con roles Admin, Abogado y Cliente...");

            // 1. Usuarios con roles (Admin, Abogado, Cliente)
            var admin = new Admin(
                "Admin",
                "Sistema",
                "00000000",
                "admin@legalmanager.local",
                passwordHasher.Hash("Admin123!"));
            admin.ConfirmEmail();
            context.Set<Admin>().Add(admin);

            var lawyer = new Lawyer(
                "Mateo",
                "Quiroga",
                "30111222",
                "abogado@legalmanager.local",
                passwordHasher.Hash("Abogado123!"),
                "T° 50 F° 123",
                "341-555-1234",
                ["Civil", "Familia", "Comercial"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\",\"15:30\",\"17:00\"]}");
            lawyer.ConfirmEmail();
            context.Set<Lawyer>().Add(lawyer);

            var client = new Client(
                "Nicolás",
                "Pereyra",
                "40999888",
                "cliente@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-8899",
                "Bv. Oroño 1234, Rosario");
            client.ConfirmEmail();
            context.Set<Client>().Add(client);

            await context.SaveChangesAsync();

            // 2. Expedientes (Cases)
            // Caso 1: Activo
            var case1 = new Case(
                "EXP-2026-001",
                "Divorcio vincular de común acuerdo",
                "Familia",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-1)),
                "Trámite de divorcio vincular presentado de común acuerdo con propuesta reguladora de bienes familiares.",
                "Audiencia fijada para ratificación y homologación judicial.",
                client.Id,
                lawyer,
                lawyer.Id);
            context.Cases.Add(case1);

            // Caso 2: Pendiente
            var case2 = new Case(
                "EXP-2026-002",
                "Sucesión testamentaria Gómez",
                "Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-15)),
                "Apertura de juicio sucesorio testamentario, inventario y avalúo de bienes relictos.",
                "A la espera de informes de la Dirección Provincial del Registro General.",
                client.Id,
                lawyer,
                lawyer.Id);
            case2.ChangeStatus(CaseStatus.Iniciado);
            context.Cases.Add(case2);

            // Caso 3: Cerrado
            var case3 = new Case(
                "EXP-2026-003",
                "Cobro ejecutivo de pagaré",
                "Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-3)),
                "Juicio ejecutivo por cobro de pagaré comercial con embargo preventivo trabado.",
                "Convenio de cancelación extrajudicial homologado e íntegramente cancelado.",
                client.Id,
                lawyer,
                admin.Id);
            case3.ChangeStatus(CaseStatus.Cerrado);
            context.Cases.Add(case3);

            await context.SaveChangesAsync();

            // 3. Documentos (PDFs reales en IFileStorage)
            var samplePdfBytes = Encoding.ASCII.GetBytes(
                "%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
                "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n" +
                "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R >>\nendobj\n" +
                "4 0 obj\n<< /Length 44 >>\nstream\nBT /F1 12 Tf 100 700 Td (Documento Legal) Tj ET\nendstream\nendobj\nxref\n0 5\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000214 00000 n \ntrailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n308\n%%EOF\n"
            );

            // Doc 1 (Caso 1)
            var path1 = await fileStorage.SaveAsync(case1.Id, "Demanda_Inicial.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc1 = new Document(case1.Id, "Demanda_Inicial.pdf", path1, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer.Id);
            context.Documents.Add(doc1);

            // Doc 2 (Caso 1)
            var path2 = await fileStorage.SaveAsync(case1.Id, "Convenio_Regulador.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc2 = new Document(case1.Id, "Convenio_Regulador.pdf", path2, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, lawyer.Id);
            context.Documents.Add(doc2);

            // Doc 3 (Caso 2)
            var path3 = await fileStorage.SaveAsync(case2.Id, "Testamento_Olografo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc3 = new Document(case2.Id, "Testamento_Olografo.pdf", path3, "application/pdf", samplePdfBytes.Length, DocumentType.Prueba, lawyer.Id);
            context.Documents.Add(doc3);

            // Doc 4 (Caso 3: Resumen IA)
            var summaryText = "Expediente de cobro ejecutivo finalizado con éxito. El demandado saldó el total de la deuda según convenio.";
            var path4 = await fileStorage.SaveAsync(case3.Id, "ResumenIA.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc4 = Document.CreateAiSummary(case3.Id, "ResumenIA.pdf", path4, summaryText, lawyer.Id);
            doc4.Approve(admin.Id);
            context.Documents.Add(doc4);

            // Doc 5 (En papelera para pruebas)
            var path5 = await fileStorage.SaveAsync(case1.Id, "Borrador_Antiguo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc5 = new Document(case1.Id, "Borrador_Antiguo.pdf", path5, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer.Id);
            doc5.Deactivate();
            context.Documents.Add(doc5);

            // 4. Turnos (Appointments)
            // Turno 1: Mañana (Pendiente)
            var app1 = new Appointment(
                "Solicitud de turno",
                DateOnly.FromDateTime(DateTime.Now.AddDays(1)),
                new TimeOnly(10, 0),
                new TimeOnly(11, 0),
                "Consulta inicial por sucesión",
                "Civil",
                "Oficina Central - Piso 2",
                "Reunión presencial para revisión de documentación hereditaria.",
                client.Id,
                lawyer.Id,
                case2.Id);
            context.Appointments.Add(app1);

            // Turno 2: Próxima semana (Confirmado)
            var app2 = new Appointment(
                "Firma de convenio regulador",
                DateOnly.FromDateTime(DateTime.Now.AddDays(3)),
                new TimeOnly(11, 0),
                new TimeOnly(12, 0),
                "Firma de convenio",
                "Familia",
                "Sala de Reuniones A",
                "Firma de escrito conjunto de divorcio.",
                client.Id,
                lawyer.Id,
                case1.Id);
            app2.Confirm();
            context.Appointments.Add(app2);

            // Turno 3: Pasado (Finalizado)
            var app3 = new Appointment(
                "Entrevista preliminar de divorcio",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-7)),
                new TimeOnly(15, 0),
                new TimeOnly(16, 0),
                "Consulta preliminar",
                "Familia",
                "Oficina 104",
                "Primera reunión informativa con el cliente.",
                client.Id,
                lawyer.Id,
                case1.Id);
            app3.Confirm();
            context.Appointments.Add(app3);

            // Turno 4: En papelera para pruebas
            var app4 = new Appointment(
                "Turno reprogramado anterior",
                DateOnly.FromDateTime(DateTime.Now.AddDays(5)),
                new TimeOnly(16, 0),
                new TimeOnly(17, 0),
                "Revisión documental",
                "Civil",
                "Despacho B",
                "Cancelado por cambio de fecha.",
                client.Id,
                lawyer.Id,
                case2.Id);
            app4.Deactivate();
            context.Appointments.Add(app4);

            await context.SaveChangesAsync();

            // 5. Seed Demo Estudio Jurídico Pablo Cantori
            var pabloAdmin = new Admin(
                "Pablo",
                "Cantori (Titular)",
                "31456780",
                "admin.cantori@estudiocantori.com.ar",
                passwordHasher.Hash("Pablo123!"));
            pabloAdmin.ConfirmEmail();
            context.Set<Admin>().Add(pabloAdmin);

            var pabloLawyer = new Lawyer(
                "Pablo",
                "Cantori",
                "31456789",
                "pablo@estudiocantori.com.ar",
                passwordHasher.Hash("Pablo123!"),
                "LIV040",
                "5493471594060",
                ["Laboral", "ART y Accidentes de Trabajo", "Accidentes de Tránsito", "Sucesiones", "Empresas"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:00\",\"11:00\",\"12:00\",\"13:00\",\"14:00\",\"15:00\",\"16:00\",\"17:00\"]}");
            pabloLawyer.ConfirmEmail();
            context.Set<Lawyer>().Add(pabloLawyer);

            var joaquinLawyer = new Lawyer(
                "Joaquín",
                "Méndez",
                "34222111",
                "joaquin@estudiocantori.com.ar",
                passwordHasher.Hash("Joaquin123!"),
                "T° 52 F° 104",
                "5493415552200",
                ["Civil", "Salud / Amparos"],
                "{\"days\":[1,3,5],\"slots\":[\"09:00\",\"10:00\",\"11:00\",\"12:00\"]}");
            joaquinLawyer.ConfirmEmail();
            context.Set<Lawyer>().Add(joaquinLawyer);

            var gonzaloLawyer = new Lawyer(
                "Gonzalo",
                "Pereyra",
                "33888777",
                "gonzalo@estudiocantori.com.ar",
                passwordHasher.Hash("Gonzalo123!"),
                "T° 51 F° 88",
                "5493415553300",
                ["Civil", "Comercial", "Empresas"],
                "{\"days\":[2,4],\"slots\":[\"10:00\",\"11:30\",\"14:00\",\"15:30\"]}");
            gonzaloLawyer.ConfirmEmail();
            context.Set<Lawyer>().Add(gonzaloLawyer);

            var lauraClient = new Client(
                "Laura",
                "Gómez",
                "29555444",
                "laura.gomez@gmail.com",
                passwordHasher.Hash("Laura123!"),
                "5493415552481",
                "Bv. Oroño 845, Piso 3, Rosario");
            lauraClient.ConfirmEmail();
            context.Set<Client>().Add(lauraClient);

            var carlosClient = new Client(
                "Carlos",
                "Ramírez",
                "27111222",
                "carlos.ramirez@gmail.com",
                passwordHasher.Hash("Carlos123!"),
                "5493415558910",
                "Av. Pellegrini 1420, Rosario");
            carlosClient.ConfirmEmail();
            context.Set<Client>().Add(carlosClient);

            await context.SaveChangesAsync();

            var cantoriCase1 = new Case(
                "EXP-2026-C01",
                "Gómez, Carlos c/ Obra Social s/ Amparo de Salud",
                "Salud / Amparos, Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-15)),
                "Acción de amparo con medida cautelar por cobertura integral de medicación.",
                "Caso compartido en firma conjunta con Joaquín Méndez.",
                carlosClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase1.AddLawyer(joaquinLawyer);
            cantoriCase1.UpdateCantoriMeta(
                isExtrajudicial: false,
                cuij: "21-02948172-4",
                court: "Juzgado Federal N° 2 — Rosario",
                opposingParty: "Obra Social Provincial",
                nextHearingDate: DateOnly.FromDateTime(DateTime.Now.AddDays(5)),
                nextHearingTime: "10:30",
                nextHearingLocation: "Juzgado Federal N° 2 — Rosario",
                nextHearingNotes: "Control de cumplimiento de medida cautelar.",
                timelineJson: "[{\"id\":\"tl-102\",\"date\":\"" + DateTime.Now.AddDays(-5).ToString("yyyy-MM-dd") + "\",\"text\":\"Medida cautelar concedida. Oficio diligenciado a la obra social.\",\"author\":\"Joaquín Méndez\",\"clientVisible\":true},{\"id\":\"tl-103\",\"date\":\"" + DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd") + "\",\"text\":\"Nota interna: coordinar con Joaquín seguimiento telefónico.\",\"author\":\"Pablo Cantori\",\"clientVisible\":false}]");
            context.Cases.Add(cantoriCase1);

            var cantoriCase2 = new Case(
                "EXT-2026-003",
                "Gómez, Laura — Accidente de Tránsito (Reclamo aseguradora)",
                "Accidentes de Tránsito, Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-6)),
                "Reclamo extrajudicial por choque en Av. Pellegrini y Balcarce.",
                "Falta recibir presupuesto final del taller para cerrar acuerdo.",
                lauraClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase2.ChangeStatus(CaseStatus.Iniciado);
            cantoriCase2.UpdateCantoriMeta(
                isExtrajudicial: true,
                opposingParty: "La Segunda Cooperativa de Seguros",
                timelineJson: "[{\"id\":\"tl-301\",\"date\":\"" + DateTime.Now.AddDays(-4).ToString("yyyy-MM-dd") + "\",\"text\":\"Reclamo extrajudicial ingresado ante la compañía aseguradora.\",\"author\":\"Pablo Cantori\",\"clientVisible\":true}]",
                checklistJson: "{\"templateKey\":\"transito\",\"items\":[{\"id\":\"c-1\",\"label\":\"DNI (anverso y reverso)\",\"checked\":true},{\"id\":\"c-2\",\"label\":\"Licencia de conducir vigente\",\"checked\":true},{\"id\":\"c-3\",\"label\":\"Denuncia administrativa en tu seguro\",\"checked\":true},{\"id\":\"c-4\",\"label\":\"Presupuesto de reparación del vehículo\",\"checked\":false}]}");
            context.Cases.Add(cantoriCase2);

            var cantoriCase3 = new Case(
                "EXP-2026-C04",
                "Ramírez, Carlos c/ Prevención ART s/ Accidente In Itinere",
                "ART y Accidentes de Trabajo, Laboral",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-18)),
                "Determinación de incapacidad laboral ante Comisión Médica.",
                "Coordinado con el Dr. Ricardo Martínez (médico legista).",
                carlosClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase3.AddLawyer(joaquinLawyer);
            cantoriCase3.UpdateCantoriMeta(
                isExtrajudicial: false,
                cuij: "21-05519033-8",
                court: "Comisión Médica N° 7 (SRT) / Juzg. Laboral Rosario",
                opposingParty: "Prevención ART S.A.",
                medicalExpert: "Dr. Ricardo Martínez (Médico Legista — Junta Médica)",
                nextHearingDate: DateOnly.FromDateTime(DateTime.Now.AddDays(1)),
                nextHearingTime: "11:00",
                nextHearingLocation: "Comisión Médica N° 7 — Bv. Oroño 1200, Rosario",
                nextHearingNotes: "Asistir con DNI original y estudios médicos impresos.",
                criticalDeadlineDate: DateOnly.FromDateTime(DateTime.Now.AddDays(5)),
                criticalDeadlineLabel: "Presentar estudios ante Comisión Médica");
            context.Cases.Add(cantoriCase3);

            var cantoriCase4 = new Case(
                "EXP-2026-C05",
                "Gómez, Alberto s/ Sucesión Ab Intestato",
                "Sucesiones, Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-30)),
                "Sucesión ab intestato con dos bienes registrables.",
                "Próxima audiencia de testigos confirmada.",
                lauraClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase4.UpdateCantoriMeta(
                isExtrajudicial: false,
                cuij: "21-01839201-7",
                court: "Juzgado Civil y Comercial 7ª Nom. — Rosario",
                nextHearingDate: DateOnly.FromDateTime(DateTime.Now.AddDays(9)),
                nextHearingTime: "09:30",
                nextHearingLocation: "Tribunales Provinciales — Balcarce 1651, Puerta Principal",
                nextHearingNotes: "Declaración de testigos y ratificación de herederos. Llevar DNI.",
                timelineJson: "[{\"id\":\"tl-503\",\"date\":\"" + DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd") + "\",\"text\":\"Oficio respondido. Fijada audiencia de testigos para la próxima semana.\",\"author\":\"Pablo Cantori\",\"clientVisible\":true},{\"id\":\"tl-502\",\"date\":\"" + DateTime.Now.AddDays(-10).ToString("yyyy-MM-dd") + "\",\"text\":\"Prueba informativa diligenciada al Registro de la Propiedad.\",\"author\":\"Pablo Cantori\",\"clientVisible\":true}]");
            context.Cases.Add(cantoriCase4);

            var cantoriCase5 = new Case(
                "EXP-2026-C02",
                "Ramírez, Carlos s/ Prescripción Adquisitiva (Cañada de Gómez)",
                "Civil, Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-25)),
                "Juicio de usucapión veinteañal de inmueble urbano.",
                "Trabajado en firma conjunta con Gonzalo Pereyra.",
                carlosClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase5.AddLawyer(gonzaloLawyer);
            cantoriCase5.UpdateCantoriMeta(
                isExtrajudicial: false,
                cuij: "21-04118290-1",
                court: "Juzgado Civil y Comercial 1ª Nom. — Cañada de Gómez",
                opposingParty: "Titulares registrales");
            context.Cases.Add(cantoriCase5);

            var cantoriCase6 = new Case(
                "EXP-2026-C06",
                "Despido sin causa y diferencias salariales (Intercambio telegráfico)",
                "Laboral",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-6)),
                "Reclamo laboral por despido sin causa, trabajo parcialmente no registrado e indemnización Art. 245 LCT.",
                "Intercambio telegráfico en curso. Urgente respuesta de TCL.",
                lauraClient.Id,
                pabloLawyer,
                pabloAdmin.Id);
            cantoriCase6.UpdateCantoriMeta(
                isExtrajudicial: true,
                opposingParty: "Metalúrgica Rosario S.R.L.",
                timelineJson: "[{\"id\":\"tl-602\",\"date\":\"" + DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd") + "\",\"text\":\"Se remitió telegrama laboral intimando registro y pago de indemnización.\",\"author\":\"Pablo Cantori\",\"clientVisible\":true},{\"id\":\"tl-601\",\"date\":\"" + DateTime.Now.AddDays(-6).ToString("yyyy-MM-dd") + "\",\"text\":\"Consulta inicial y análisis de recibos de sueldo.\",\"author\":\"Pablo Cantori\",\"clientVisible\":true}]",
                checklistJson: "{\"templateKey\":\"despidos\",\"items\":[{\"id\":\"chk-601\",\"label\":\"DNI (anverso y reverso)\",\"checked\":true},{\"id\":\"chk-602\",\"label\":\"Recibos de sueldo (últimos 12 meses)\",\"checked\":true},{\"id\":\"chk-603\",\"label\":\"Telegramas laborales enviados y recibidos\",\"checked\":false},{\"id\":\"chk-604\",\"label\":\"Mensajes, mails o comunicaciones del empleador\",\"checked\":false},{\"id\":\"chk-605\",\"label\":\"Liquidación final (si fue entregada)\",\"checked\":false}]}",
                criticalDeadlineDate: DateOnly.FromDateTime(DateTime.Now.AddDays(2)),
                criticalDeadlineLabel: "Vence plazo 48 hs para contestar TCL");
            context.Cases.Add(cantoriCase6);

            await context.SaveChangesAsync();

            var cPath1 = await fileStorage.SaveAsync(cantoriCase1.Id, "Resolucion_Medida_Cautelar.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            context.Documents.Add(new Document(cantoriCase1.Id, "Resolucion_Medida_Cautelar.pdf", cPath1, "application/pdf", samplePdfBytes.Length, DocumentType.Expediente, pabloLawyer.Id));

            var cPath2 = await fileStorage.SaveAsync(cantoriCase1.Id, "Estrategia_Interna_Amparo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var cDocInternal = new Document(cantoriCase1.Id, "Estrategia_Interna_Amparo.pdf", cPath2, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, pabloLawyer.Id);
            cDocInternal.SetVisibility(false);
            context.Documents.Add(cDocInternal);

            var cPath3 = await fileStorage.SaveAsync(cantoriCase4.Id, "Poder_General_Interno.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var cDocSucesionInternal = new Document(cantoriCase4.Id, "Poder_General_Interno.pdf", cPath3, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, pabloLawyer.Id);
            cDocSucesionInternal.SetVisibility(false);
            context.Documents.Add(cDocSucesionInternal);

            var cApp1 = new Appointment(
                "Audiencia presencial — Junta Médica",
                DateOnly.FromDateTime(DateTime.Now.AddDays(1)),
                new TimeOnly(11, 0),
                new TimeOnly(12, 0),
                "Junta Médica ART (llevar DNI y estudios)",
                "Laboral",
                "Comisión Médica N° 7 — Bv. Oroño 1200",
                "Asiste el Dr. Ricardo Martínez.",
                carlosClient.Id,
                pabloLawyer.Id,
                cantoriCase3.Id);
            cApp1.Confirm();
            context.Appointments.Add(cApp1);

            var cApp2 = new Appointment(
                "Consulta por accidente — Presupuesto",
                DateOnly.FromDateTime(DateTime.Now.AddDays(2)),
                new TimeOnly(15, 0),
                new TimeOnly(15, 30),
                "Traer presupuesto del taller por choque",
                "Accidentes de Tránsito",
                "Videollamada Google Meet",
                "Consulta por videollamada con el Dr. Pablo Cantori.",
                lauraClient.Id,
                pabloLawyer.Id,
                cantoriCase2.Id,
                isVirtual: true,
                meetingUrl: "https://meet.google.com/cantori-consulta-demo");
            context.Appointments.Add(cApp2);

            await context.SaveChangesAsync();

            logger.LogInformation("Seed de datos ficticios + Demo Estudio Cantori completado exitosamente.");
        }
    }
}
