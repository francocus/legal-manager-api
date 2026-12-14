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
            var hasTifDefenseDates = await context.Appointments.AnyAsync(a =>
                a.Title == "Consulta inicial por sucesión" && a.Date == new DateOnly(2026, 12, 16));

            // Si falta alguno de los roles de prueba, la marca de la seed del TIF o las fechas de defensa,
            // o si se solicitó explícitamente, forzamos el reseteo limpio completo.
            if (!hasDemoLawyer || !hasDemoClient || !hasTifSeed || !hasTifDefenseDates)
            {
                logger.LogInformation("No se detectó la seed completa del TIF para el 16/12/2026. Forzando reinicialización limpia...");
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

            logger.LogInformation("Iniciando seed completa del TIF con roles Admin, Abogados y Clientes...");

            // 1. Usuarios con roles (Admin, 3 Abogados, 3 Clientes activos + 1 Cliente en Papelera)
            var admin = new Admin(
                "Admin",
                "Sistema",
                "00000000",
                "admin@legalmanager.local",
                passwordHasher.Hash("Admin123!"));
            admin.ConfirmEmail();
            context.Set<Admin>().Add(admin);

            var lawyer1 = new Lawyer(
                "Mateo",
                "Quiroga",
                "30111222",
                "abogado@legalmanager.local",
                passwordHasher.Hash("Abogado123!"),
                "T° 50 F° 123",
                "341-555-1234",
                ["Civil", "Familia", "Comercial"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\",\"15:30\",\"17:00\"]}");
            lawyer1.ConfirmEmail();
            context.Set<Lawyer>().Add(lawyer1);

            var lawyer2 = new Lawyer(
                "Sofía",
                "Martínez",
                "32444555",
                "sofia.martinez@legalmanager.local",
                passwordHasher.Hash("Abogado123!"),
                "T° 54 F° 218",
                "341-555-2345",
                ["Laboral", "Civil"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"09:00\",\"10:30\",\"12:00\",\"14:00\",\"15:30\"]}");
            lawyer2.ConfirmEmail();
            context.Set<Lawyer>().Add(lawyer2);

            var lawyer3 = new Lawyer(
                "Martín",
                "López",
                "29777888",
                "martin.lopez@legalmanager.local",
                passwordHasher.Hash("Abogado123!"),
                "T° 48 F° 091",
                "341-555-3456",
                ["Penal", "Comercial"],
                "{\"days\":[1,2,3,4,5],\"slots\":[\"10:30\",\"12:00\",\"14:00\",\"15:30\",\"17:00\"]}");
            lawyer3.ConfirmEmail();
            context.Set<Lawyer>().Add(lawyer3);

            var client1 = new Client(
                "Agustín",
                "Angelini",
                "40999888",
                "cliente@legalmanager.local",
                passwordHasher.Hash("Cliente123!"),
                "341-555-8899",
                "Bv. Oroño 1234, Rosario");
            client1.ConfirmEmail();
            context.Set<Client>().Add(client1);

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

            // 2. Expedientes (8 casos: cubre Activo, Pendiente, Cerrado, las 5 áreas legales, multi-área, multi-abogado y Papelera)
            var case1 = new Case(
                "EXP-2026-001",
                "Divorcio vincular de común acuerdo",
                "Familia",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-1)),
                "Trámite de divorcio vincular presentado de común acuerdo con propuesta reguladora de bienes familiares.",
                "Audiencia fijada para ratificación y homologación judicial.",
                client1.Id,
                lawyer1,
                lawyer1.Id);
            context.Cases.Add(case1);

            var case2 = new Case(
                "EXP-2026-002",
                "Sucesión testamentaria Gómez",
                "Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-18)),
                "Apertura de juicio sucesorio testamentario, inventario y avalúo de bienes relictos.",
                "A la espera de informes de la Dirección Provincial del Registro General.",
                client1.Id,
                lawyer1,
                lawyer1.Id);
            case2.ChangeStatus(CaseStatus.Pendiente);
            context.Cases.Add(case2);

            var case3 = new Case(
                "EXP-2026-003",
                "Cobro ejecutivo de pagaré",
                "Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddMonths(-3)),
                "Juicio ejecutivo por cobro de pagaré comercial con embargo preventivo trabado.",
                "Convenio de cancelación extrajudicial homologado e íntegramente cancelado.",
                client1.Id,
                lawyer1,
                admin.Id);
            case3.ChangeStatus(CaseStatus.Cerrado);
            context.Cases.Add(case3);

            // Caso 4: Laboral + Multi-abogado (Sofía + Mateo)
            var case4 = new Case(
                "EXP-2026-004",
                "Despido injustificado e indemnización",
                "Laboral",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-25)),
                "Demanda laboral por despido sin justa causa, diferencias salariales y entrega de certificados Art. 80 LCT.",
                "Contestación de demanda presentada. Pendiente audiencia de conciliación.",
                client2.Id,
                lawyer2,
                lawyer2.Id);
            case4.AddLawyer(lawyer1);
            context.Cases.Add(case4);

            // Caso 5: Penal (aislado para Dr. Martín López y Admin)
            var case5 = new Case(
                "EXP-2026-005",
                "Defensa en causa penal — Lesiones culposas",
                "Penal",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-12)),
                "Asistencia técnica en etapa de investigación penal preparatoria por siniestro vial.",
                "Pericia accidentológica en curso ante Fiscalía.",
                client3.Id,
                lawyer3,
                lawyer3.Id);
            context.Cases.Add(case5);

            // Caso 6: Multi-área ("Civil, Comercial") + Multi-abogado (Mateo + Martín)
            var case6 = new Case(
                "EXP-2026-006",
                "Incumplimiento contractual y daños y perjuicios",
                "Civil, Comercial",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-20)),
                "Reclamo por incumplimiento de contrato de suministro comercial y reparación de daños emergentes.",
                "Prueba documental ofrecida. Pendiente informe pericial contable.",
                client2.Id,
                lawyer1,
                admin.Id);
            case6.AddLawyer(lawyer3);
            context.Cases.Add(case6);

            // Caso 7: Pendiente + Multi-área ("Laboral, Civil")
            var case7 = new Case(
                "EXP-2026-007",
                "Accidente de trabajo in itinere",
                "Laboral, Civil",
                DateOnly.FromDateTime(DateTime.Now.AddDays(-9)),
                "Determinación de incapacidad laboral ante Comisión Médica y eventual acción civil.",
                "A la espera de turno para junta médica evaluadora.",
                client3.Id,
                lawyer2,
                lawyer2.Id);
            case7.ChangeStatus(CaseStatus.Pendiente);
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
                lawyer1,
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

            // Escrito (Caso 1)
            var path1 = await fileStorage.SaveAsync(case1.Id, "Demanda_Inicial.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc1 = new Document(case1.Id, "Demanda_Inicial.pdf", path1, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer1.Id);
            context.Documents.Add(doc1);

            // Contrato (Caso 1)
            var path2 = await fileStorage.SaveAsync(case1.Id, "Convenio_Regulador.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc2 = new Document(case1.Id, "Convenio_Regulador.pdf", path2, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, lawyer1.Id);
            context.Documents.Add(doc2);

            // Prueba (Caso 2)
            var path3 = await fileStorage.SaveAsync(case2.Id, "Testamento_Olografo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc3 = new Document(case2.Id, "Testamento_Olografo.pdf", path3, "application/pdf", samplePdfBytes.Length, DocumentType.Prueba, lawyer1.Id);
            context.Documents.Add(doc3);

            // Escrito (Caso 4)
            var path4 = await fileStorage.SaveAsync(case4.Id, "Contestacion_Demanda_Laboral.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc4 = new Document(case4.Id, "Contestacion_Demanda_Laboral.pdf", path4, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer2.Id);
            context.Documents.Add(doc4);

            // Expediente (Caso 5 - cubre DocumentType.Expediente)
            var path5 = await fileStorage.SaveAsync(case5.Id, "Caratula_Y_Actuaciones_Penales.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc5 = new Document(case5.Id, "Caratula_Y_Actuaciones_Penales.pdf", path5, "application/pdf", samplePdfBytes.Length, DocumentType.Expediente, lawyer3.Id);
            context.Documents.Add(doc5);

            // Contrato (Caso 6)
            var path6 = await fileStorage.SaveAsync(case6.Id, "Contrato_Suministro_Comercial.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc6 = new Document(case6.Id, "Contrato_Suministro_Comercial.pdf", path6, "application/pdf", samplePdfBytes.Length, DocumentType.Contrato, lawyer1.Id);
            context.Documents.Add(doc6);

            // Resumen IA Aprobado (Caso 3)
            var summaryApprovedText = "Expediente de cobro ejecutivo finalizado con éxito. El demandado saldó el total de la deuda según convenio homologado.";
            var path7 = await fileStorage.SaveAsync(case3.Id, "ResumenIA_EXP-2026-003.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc7 = Document.CreateAiSummary(case3.Id, "ResumenIA_EXP-2026-003.pdf", path7, summaryApprovedText, lawyer1.Id);
            doc7.Approve(admin.Id);
            context.Documents.Add(doc7);

            // Resumen IA Pendiente de Revisión (Caso 6 - permite aprobar en vivo durante la defensa)
            var summaryPendingText = "Resumen generado por IA sobre demanda de incumplimiento contractual y prueba pericial pendiente.";
            var path8 = await fileStorage.SaveAsync(case6.Id, "ResumenIA_Pendiente_EXP-2026-006.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc8 = Document.CreateAiSummary(case6.Id, "ResumenIA_Pendiente_EXP-2026-006.pdf", path8, summaryPendingText, lawyer1.Id);
            context.Documents.Add(doc8);

            // Constancia PDF generada (Caso 2 - DocumentType.Generado sin IA)
            var path9 = await fileStorage.SaveAsync(case2.Id, "Constancia_EXP-2026-002.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc9 = new Document(case2.Id, "Constancia_EXP-2026-002.pdf", path9, "application/pdf", samplePdfBytes.Length, DocumentType.Generado, lawyer1.Id);
            context.Documents.Add(doc9);

            // Documento en Papelera para pruebas
            var path10 = await fileStorage.SaveAsync(case1.Id, "Borrador_Antiguo.pdf", new MemoryStream(samplePdfBytes), "application/pdf");
            var doc10 = new Document(case1.Id, "Borrador_Antiguo.pdf", path10, "application/pdf", samplePdfBytes.Length, DocumentType.Escrito, lawyer1.Id);
            doc10.Deactivate();
            context.Documents.Add(doc10);

            // 4. Turnos (8 turnos centrados en la semana de la defensa del 16/12/2026)
            // Turno 1: Miércoles 16/12 (Pendiente — Agustín con Mateo, listo para confirmar/cancelar en vivo)
            var app1 = new Appointment(
                "Consulta inicial por sucesión",
                new DateOnly(2026, 12, 16),
                new TimeOnly(10, 30),
                new TimeOnly(12, 0),
                "Revisión de documentación hereditaria",
                "Civil",
                "Oficina Central - Piso 2",
                "Reunión presencial para revisión de partidas y testamento.",
                client1.Id,
                lawyer1.Id,
                case2.Id);
            context.Appointments.Add(app1);

            // Turno 2: Miércoles 16/12 (Pendiente SIN expediente — Primera consulta)
            var app2 = new Appointment(
                "Primera consulta legal",
                new DateOnly(2026, 12, 16),
                new TimeOnly(14, 0),
                new TimeOnly(15, 30),
                "Asesoramiento comercial preventivo",
                "Comercial",
                "Oficina Central - Sala 1",
                "Consulta sin expediente previo para evaluar inicio de trámite.",
                client3.Id,
                lawyer3.Id,
                null);
            context.Appointments.Add(app2);

            // Turno 3: Jueves 17/12 (Confirmado — Agustín con Mateo, sigue activo tras la defensa de las 19:30)
            var app3 = new Appointment(
                "Audiencia de ratificación",
                new DateOnly(2026, 12, 17),
                new TimeOnly(15, 30),
                new TimeOnly(17, 0),
                "Control previo a audiencia de divorcio",
                "Familia",
                "Oficina Central - Piso 2",
                "Traer DNI original y copia del convenio firmado.",
                client1.Id,
                lawyer1.Id,
                case1.Id);
            app3.Confirm();
            context.Appointments.Add(app3);

            // Turno 4: Jueves 17/12 con Sofía (Confirmado)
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
                lawyer2.Id,
                case4.Id);
            app4.Confirm();
            context.Appointments.Add(app4);

            // Turno 5: Viernes 18/12 (Confirmado)
            var app5 = new Appointment(
                "Firma de convenio regulador",
                new DateOnly(2026, 12, 18),
                new TimeOnly(12, 0),
                new TimeOnly(13, 30),
                "Firma de convenio",
                "Familia",
                "Sala de Reuniones A",
                "Firma de escrito conjunto de divorcio.",
                client1.Id,
                lawyer1.Id,
                case1.Id);
            app5.Confirm();
            context.Appointments.Add(app5);

            // Turno 6: Viernes 18/12 (Cancelado — cubre el 4.º estado)
            var app6 = new Appointment(
                "Revisión de oficios judiciales",
                new DateOnly(2026, 12, 18),
                new TimeOnly(9, 0),
                new TimeOnly(10, 30),
                "Control de oficios diligenciados",
                "Civil",
                "Oficina Central - Piso 2",
                "Cancelado por reprogramación solicitada por el cliente.",
                client1.Id,
                lawyer1.Id,
                case2.Id);
            app6.Cancel();
            context.Appointments.Add(app6);

            // Turno 7: Viernes 11/12 (Pasado -> Finalizado)
            var app7 = new Appointment(
                "Entrevista de cierre comercial",
                new DateOnly(2026, 12, 11),
                new TimeOnly(15, 30),
                new TimeOnly(17, 0),
                "Entrega de constancia de pago",
                "Comercial",
                "Oficina 104",
                "Reunión de cierre tras homologación de acuerdo.",
                client1.Id,
                lawyer1.Id,
                case3.Id);
            app7.Confirm();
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
                lawyer1.Id,
                case2.Id);
            app8.Deactivate();
            context.Appointments.Add(app8);

            await context.SaveChangesAsync();

            logger.LogInformation("Seed completa del TIF finalizada: 8 usuarios (1 en papelera), 8 expedientes (1 en papelera), 10 documentos (1 en papelera) y 8 turnos (1 en papelera).");
        }
    }
}
