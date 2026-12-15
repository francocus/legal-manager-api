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

            // Verificamos si la seed completa del TIF ya está cargada en la base de datos
            var hasDemoLawyer = await context.Set<Lawyer>().AnyAsync(l => l.Email == "abogado@legalmanager.local");
            var hasDemoClient = await context.Set<Client>().AnyAsync(c => c.Email == "cliente@legalmanager.local");
            var hasTifSeed = await context.Cases.AnyAsync(c => c.CaseNumber == "EXP-2026-008");
            var hasUnlinkedClient = await context.Set<Client>().AnyAsync(c => c.Email == "camila.sosa@legalmanager.local");
            var hasUnverifiedLawyer = await context.Set<Lawyer>().AnyAsync(l => l.Email == "sofia.mendoza@legalmanager.local");
            var hasUnverifiedClient = await context.Set<Client>().AnyAsync(c => c.Email == "martin.gomez@legalmanager.local");

            // Si falta alguno de los roles de prueba, la marca de la seed del TIF o los usuarios sin verificar,
            // o si se solicitó explícitamente, forzamos el reseteo limpio completo.
            if (!hasDemoLawyer || !hasDemoClient || !hasTifSeed || !hasUnlinkedClient || !hasUnverifiedLawyer || !hasUnverifiedClient)
            {
                logger.LogInformation("No se detectó la seed actualizada del TIF. Forzando reinicialización limpia...");
                forceReset = true;
            }
            else if (!forceReset)
            {
                logger.LogInformation("La base de datos ya contiene la seed completa del TIF, se omite el seed.");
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

            logger.LogInformation("Iniciando seed completa del TIF con Mateo Quiroga, clientes vinculados/no vinculados y datos de defensa...");

            // 1. Usuarios con roles (1 Admin, 1 Abogado único, 4 Clientes activos + 1 Cliente en Papelera)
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
                ["Civil", "Comercial", "Penal", "Laboral", "Familia"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\",\"15:30\",\"17:00\"]}");
            lawyer.ConfirmEmail();
            context.Set<Lawyer>().Add(lawyer);

            // Abogada SIN verificar correo (para validar bloqueo de acceso y verificación manual por Admin)
            var unverifiedLawyer = new Lawyer(
                "Sofía",
                "Mendoza",
                "33888777",
                "sofia.mendoza@legalmanager.local",
                passwordHasher.Hash("Abogado123!"),
                "T° 54 F° 310",
                "341-555-3344",
                ["Civil", "Familia"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\"]}");
            context.Set<Lawyer>().Add(unverifiedLawyer);

            // Cliente principal (perfil completo)
            var client1 = new Client(
                "Nicolás",
                "Pereyra",
                "40999888",
                "cliente@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-8899",
                "Bv. Oroño 1234, Rosario");
            client1.ConfirmEmail();
            context.Set<Client>().Add(client1);

            // Cliente 2 (perfil completo, vinculada a Mateo)
            var client2 = new Client(
                "Valentina",
                "Rossi",
                "38654321",
                "valentina.rossi@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-6677",
                "Av. Pellegrini 1850, Rosario");
            client2.ConfirmEmail();
            context.Set<Client>().Add(client2);

            // Cliente 3 con perfil incompleto (sin dirección) para demostrar el aviso de "Completá tu perfil"
            var client3 = new Client(
                "Lucas",
                "Fernández",
                "41222333",
                "lucas.fernandez@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-7711",
                null);
            client3.ConfirmEmail();
            context.Set<Client>().Add(client3);

            // Cliente 4 SIN vínculo con Mateo (visible para Admin, oculta en "Mis Clientes" y "Agendar turno" de Mateo)
            var unlinkedClient = new Client(
                "Camila",
                "Sosa",
                "39456123",
                "camila.sosa@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-4455",
                "San Martín 980, Rosario");
            unlinkedClient.ConfirmEmail();
            context.Set<Client>().Add(unlinkedClient);

            // Cliente 5 SIN verificar correo (para validar bloqueo de acceso y verificación manual por Admin)
            var unverifiedClient = new Client(
                "Martín",
                "Gómez",
                "42555666",
                "martin.gomez@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-2233",
                "Mitre 650, Rosario");
            context.Set<Client>().Add(unverifiedClient);

            // Cliente en Papelera para pruebas de restauración de usuarios
            var deletedClient = new Client(
                "Diego",
                "Morales",
                "35111999",
                "diego.morales@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-9000",
                "Córdoba 1420, Rosario");
            deletedClient.ConfirmEmail();
            deletedClient.Deactivate();
            context.Set<Client>().Add(deletedClient);

            await context.SaveChangesAsync();

            // 2. Expedientes (8 casos unificados bajo Mateo Quiroga: cubre EnTramite, Iniciado, Cerrado, las 5 áreas legales, multi-área y Papelera)
            var case1 = new Case(
                "EXP-2026-001",
                "Divorcio vincular de común acuerdo",
                "Familia",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-1)),
                "Trámite de divorcio vincular presentado de común acuerdo con propuesta reguladora de bienes familiares.",
                "Audiencia fijada para ratificación y homologación judicial.",
                client1.Id,
                lawyer,
                lawyer.Id);
            context.Cases.Add(case1);

            var case2 = new Case(
                "EXP-2026-002",
                "Sucesión testamentaria Pereyra",
                "Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-18)),
                "Apertura de juicio sucesorio testamentario, inventario y avalúo de bienes relictos.",
                "Relevamiento inicial de partidas y documentación hereditaria.",
                client1.Id,
                lawyer,
                lawyer.Id);
            case2.ChangeStatus(CaseStatus.Iniciado);
            context.Cases.Add(case2);

            var case3 = new Case(
                "EXP-2026-003",
                "Cobro ejecutivo de pagaré",
                "Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-3)),
                "Juicio ejecutivo por cobro de pagaré comercial con embargo preventivo trabado.",
                "Convenio de cancelación extrajudicial homologado e íntegramente cancelado.",
                client1.Id,
                lawyer,
                admin.Id);
            case3.ChangeStatus(CaseStatus.Cerrado);
            context.Cases.Add(case3);

            var case4 = new Case(
                "EXP-2026-004",
                "Despido injustificado e indemnización",
                "Laboral",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-25)),
                "Demanda laboral por despido sin justa causa, diferencias salariales y entrega de certificados Art. 80 LCT.",
                "Contestación de demanda presentada. Audiencia de conciliación programada.",
                client2.Id,
                lawyer,
                lawyer.Id);
            context.Cases.Add(case4);

            var case5 = new Case(
                "EXP-2026-005",
                "Defensa en causa penal — Lesiones culposas",
                "Penal",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-12)),
                "Asistencia técnica en etapa de investigación penal preparatoria por siniestro vial.",
                "Pericia accidentológica en curso ante Fiscalía.",
                client3.Id,
                lawyer,
                lawyer.Id);
            context.Cases.Add(case5);

            var case6 = new Case(
                "EXP-2026-006",
                "Incumplimiento contractual y daños y perjuicios",
                "Civil, Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-20)),
                "Reclamo por incumplimiento de contrato de suministro comercial y reparación de daños emergentes.",
                "Prueba documental ofrecida. Informe pericial contable en curso.",
                client2.Id,
                lawyer,
                admin.Id);
            context.Cases.Add(case6);

            var case7 = new Case(
                "EXP-2026-007",
                "Accidente de trabajo in itinere",
                "Laboral, Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-9)),
                "Determinación de incapacidad laboral ante Comisión Médica y eventual acción civil.",
                "Recopilación de estudios médicos e historia clínica inicial.",
                client3.Id,
                lawyer,
                lawyer.Id);
            case7.ChangeStatus(CaseStatus.Iniciado);
            context.Cases.Add(case7);

            // Caso 8: En Papelera para pruebas de restauración de expedientes
            var case8 = new Case(
                "EXP-2026-008",
                "Reclamo extrajudicial archivado",
                "Civil",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-2)),
                "Reclamo preliminar por medianería resuelto antes de iniciar demanda.",
                "Movido a papelera para demostración de restauración.",
                client1.Id,
                lawyer,
                admin.Id);
            case8.Deactivate();
            context.Cases.Add(case8);

            await context.SaveChangesAsync();

            // 3. Documentos (cubre los 5 DocumentType, Resumen IA Aprobado, Resumen IA Pendiente, Constancia y Papelera)
            var samplePdfBytes = Encoding.ASCII.GetBytes(
                "%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
                "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n" +
                "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R >>\nendobj\n" +
                "4 0 obj\n<< /Length 44 >>\nstream\nBT /F1 12 Tf 100 700 Td (Documento Legal) Tj ET\nendstream\nendobj\nxref\n0 5\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000214 00000 n \ntrailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n308\n%%EOF\n"
            );

            var path1 = await fileStorage.SaveAsync(case1.Id, "Demanda_Inicial.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc1 = new Document(case1.Id, "Demanda_Inicial.pdf", path1, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer.Id);
            context.Documents.Add(doc1);

            var path2 = await fileStorage.SaveAsync(case1.Id, "Convenio_Regulador.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc2 = new Document(case1.Id, "Convenio_Regulador.pdf", path2, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, lawyer.Id);
            context.Documents.Add(doc2);

            var path3 = await fileStorage.SaveAsync(case2.Id, "Testamento_Olografo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc3 = new Document(case2.Id, "Testamento_Olografo.pdf", path3, "application/pdf", samplePdfBytes.Length, DocumentType.Prueba, lawyer.Id);
            context.Documents.Add(doc3);

            var path4 = await fileStorage.SaveAsync(case4.Id, "Contestacion_Demanda_Laboral.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc4 = new Document(case4.Id, "Contestacion_Demanda_Laboral.pdf", path4, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer.Id);
            context.Documents.Add(doc4);

            var path5 = await fileStorage.SaveAsync(case5.Id, "Caratula_Y_Actuaciones_Penales.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc5 = new Document(case5.Id, "Caratula_Y_Actuaciones_Penales.pdf", path5, "application/pdf", samplePdfBytes.Length, DocumentType.Expediente, lawyer.Id);
            context.Documents.Add(doc5);

            var path6 = await fileStorage.SaveAsync(case6.Id, "Contrato_Suministro_Comercial.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc6 = new Document(case6.Id, "Contrato_Suministro_Comercial.pdf", path6, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, lawyer.Id);
            context.Documents.Add(doc6);

            var summaryApprovedText = "Expediente de cobro ejecutivo finalizado con éxito. El demandado saldó el total de la deuda según convenio homologado.";
            var path7 = await fileStorage.SaveAsync(case3.Id, "ResumenIA_EXP-2026-003.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc7 = Document.CreateAiSummary(case3.Id, "ResumenIA_EXP-2026-003.pdf", path7, summaryApprovedText, lawyer.Id);
            doc7.Approve(admin.Id);
            context.Documents.Add(doc7);

            var summaryPendingText = "Resumen generado por IA sobre demanda de incumplimiento contractual y prueba pericial en curso.";
            var path8 = await fileStorage.SaveAsync(case6.Id, "ResumenIA_Pendiente_EXP-2026-006.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc8 = Document.CreateAiSummary(case6.Id, "ResumenIA_Pendiente_EXP-2026-006.pdf", path8, summaryPendingText, lawyer.Id);
            context.Documents.Add(doc8);

            var path9 = await fileStorage.SaveAsync(case2.Id, "Constancia_EXP-2026-002.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc9 = new Document(case2.Id, "Constancia_EXP-2026-002.pdf", path9, "application/pdf", samplePdfBytes.Length, DocumentType.Generado, lawyer.Id);
            context.Documents.Add(doc9);

            var path10 = await fileStorage.SaveAsync(case1.Id, "Borrador_Antiguo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc10 = new Document(case1.Id, "Borrador_Antiguo.pdf", path10, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer.Id);
            doc10.Deactivate();
            context.Documents.Add(doc10);

            // 4. Turnos (8 turnos con distintos clientes y distintas fechas hábiles bajo Mateo Quiroga)
            // Turno 1: Viernes 11/12 (Pasado -> Realizado, Nicolás Pereyra)
            var app1 = new Appointment(
                "Entrevista de cierre comercial",
                new DateOnly(2026, 12, 11),
                new TimeOnly(15, 30),
                new TimeOnly(17, 0),
                "Entrega de constancia de pago",
                "Comercial",
                "Oficina 104",
                "Reunión de cierre tras homologación de acuerdo.",
                client1.Id,
                lawyer.Id,
                case3.Id);
            app1.Confirm();
            context.Appointments.Add(app1);

            // Turno 2: Jueves 17/12 (Solicitado — Nicolás Pereyra, posterior a la defensa del 16/12 19:30, listo para confirmar/cancelar en vivo)
            var app2 = new Appointment(
                "Consulta inicial por sucesión",
                new DateOnly(2026, 12, 17),
                new TimeOnly(10, 30),
                new TimeOnly(12, 0),
                "Revisión de documentación hereditaria",
                "Civil",
                "Oficina Central - Piso 2",
                "Reunión presencial para revisión de partidas y testamento.",
                client1.Id,
                lawyer.Id,
                case2.Id);
            context.Appointments.Add(app2);

            // Turno 3: Viernes 18/12 (Solicitado SIN expediente — Lucas Fernández, posterior a la defensa del 16/12 19:30)
            var app3 = new Appointment(
                "Primera consulta legal",
                new DateOnly(2026, 12, 18),
                new TimeOnly(10, 30),
                new TimeOnly(12, 0),
                "Asesoramiento laboral preventivo",
                "Laboral",
                "Oficina Central - Sala 1",
                "Consulta sin expediente previo para evaluar inicio de trámite.",
                client3.Id,
                lawyer.Id,
                null);
            context.Appointments.Add(app3);

            // Turno 4: Jueves 17/12 (Confirmado — Valentina Rossi)
            var app4 = new Appointment(
                "Preparación audiencia laboral",
                new DateOnly(2026, 12, 17),
                new TimeOnly(14, 0),
                new TimeOnly(15, 30),
                "Preparación de instancia conciliatoria",
                "Laboral",
                "Estudio Anexo - Sala B",
                "Repasar liquidación final y testigos propuestos.",
                client2.Id,
                lawyer.Id,
                case4.Id);
            app4.Confirm();
            context.Appointments.Add(app4);

            // Turno 5: Viernes 18/12 (Confirmado — Nicolás Pereyra)
            var app5 = new Appointment(
                "Audiencia de ratificación",
                new DateOnly(2026, 12, 18),
                new TimeOnly(12, 0),
                new TimeOnly(13, 30),
                "Control previo a audiencia de divorcio",
                "Familia",
                "Sala de Reuniones A",
                "Traer DNI original y copia del convenio firmado.",
                client1.Id,
                lawyer.Id,
                case1.Id);
            app5.Confirm();
            context.Appointments.Add(app5);

            // Turno 6: Lunes 21/12 (Confirmado — Lucas Fernández)
            var app6 = new Appointment(
                "Revisión de pericia accidentológica",
                new DateOnly(2026, 12, 21),
                new TimeOnly(10, 30),
                new TimeOnly(12, 0),
                "Análisis de informe técnico",
                "Penal",
                "Oficina Central - Piso 2",
                "Revisar conclusiones de la pericia antes de presentar observaciones.",
                client3.Id,
                lawyer.Id,
                case5.Id);
            app6.Confirm();
            context.Appointments.Add(app6);

            // Turno 7: Martes 22/12 (Cancelado — Valentina Rossi)
            var app7 = new Appointment(
                "Control de prueba pericial contable",
                new DateOnly(2026, 12, 22),
                new TimeOnly(9, 0),
                new TimeOnly(10, 30),
                "Revisión de documentación comercial",
                "Civil, Comercial",
                "Oficina Central - Piso 2",
                "Cancelado por reprogramación solicitada por el cliente.",
                client2.Id,
                lawyer.Id,
                case6.Id);
            app7.Cancel();
            context.Appointments.Add(app7);

            // Turno 8: Viernes 18/12 (En Papelera para pruebas)
            var app8 = new Appointment(
                "Turno reprogramado anterior",
                new DateOnly(2026, 12, 18),
                new TimeOnly(15, 30),
                new TimeOnly(17, 0),
                "Revisión documental",
                "Civil",
                "Despacho B",
                "Enviado a papelera por cambio de fecha.",
                client1.Id,
                lawyer.Id,
                case2.Id);
            app8.Deactivate();
            context.Appointments.Add(app8);

            await context.SaveChangesAsync();

            logger.LogInformation("Seed completa del TIF finalizada: 7 usuarios (1 en papelera, 1 cliente sin vínculo), 8 expedientes (1 en papelera), 10 documentos (1 en papelera) y 8 turnos (1 en papelera).");
        }
    }
}
