# Suivi memoire et allocations par composant - 5 heures

- Processus : PID 26075, demarre Fri Dec  4 00:06:34 2026.
- Fenetre UTC : 2026-12-04T01:52:26.389Z -> 2026-12-04T06:52:26.794Z.
- Duree : 300.01 min; echantillons runtime : 1799.
- Suivi : COMPLET.
- Charge naturelle, non controlee; aucun message ni test de charge genere.
- Deux snapshots avec GC complet autorises, avant et apres la fenetre passive; pas de GC force par le moniteur pendant la fenetre.
- Le fichier appsettings.json indiquait Messaging:ForceGcAfterConsume=true au lancement. Le moniteur ne modifie pas ce reglage; une configuration effective differente reste possible.
- Processus lance sous VS Code; le debugger et le traceur peuvent influencer le comportement.
- MB decimaux : 1 MB = 1 000 000 octets.

## Synthese verifiee

**Aucune fuite managee mise en evidence pendant ces cinq heures.** La RSS baisse de **126.878 MB** et le tas observe apres GC baisse de **1.248 MB**. Cela n'exclut pas une fuite native, intermittente ou sous une autre charge.

- Fenetre locale : **4 decembre 2026, 02:52 -> 07:52**.
- Les **1799 mesures** couvrent 02:52:36 -> 07:52:16, avec un intervalle constant de 10 secondes; les bornes de demarrage/arret expliquent l'ecart avec les 1800 mesures theoriques.
- **18444 echantillons d'allocations**, aucun evenement perdu, aucune pile absente. Le volume estime par trace est de **1966.722 MB**, contre **1959.973 MB** via les compteurs (ecart d'environ 0.34 %, compatible avec l'echantillonnage et les bornes de collecte).
- **MassTransit : 483.609 MB alloues estimes**, soit 24.6 % du volume profile; cela mesure un flux temporaire, pas une accumulation. Les piles montrent notamment les services outbox/inbox et l'initialisation EF.
- **DbContext stables** : AppDbContext **1 -> 1**, MassTransitDbContext **2 -> 2**. Ces captures ne determinent pas leurs racines de retention; leur seule presence ne prouve pas une fuite.
- La hausse de RSS du suivi precedent ne se poursuit pas : la RSS actuelle termine a **623.02 MB**, contre 694.47 MB a la fin du precedent suivi. L'intervalle entre les suivis n'a pas ete surveille.

## 1. Evolution memoire

![Evolution memoire](./memoire.svg)


| Mesure                  |  Debut |    Fin |    Min |    Max |
| ------------------------- | -------: | -------: | -------: | -------: |
| Working Set (MB)        | 749.90 | 623.02 | 623.00 | 757.69 |
| GC Heap Size (MB)       |  57.03 |  99.42 |  57.03 | 248.88 |
| GC Committed Bytes (MB) | 416.35 | 295.50 | 295.50 | 416.35 |
| GC Fragmentation (%)    |   2.61 |   2.16 |   2.06 |   2.61 |
| ThreadPool Thread Count |   6.00 |   4.00 |   4.00 |   9.00 |
| ThreadPool Queue Length |   0.00 |   0.00 |   0.00 |   1.00 |

- Collectes Gen0 : 11; Gen1 : 1; Gen2 : 0.
- Allocations cumulees par compteurs : 1959.973 MB; ce cumul ne mesure pas la retention.

![Allocations cumulees et GC](./allocations-gc.svg)

## 2. Tas retenu apres GC, par assembly declarant les types

- Total observe : 38.717 -> 37.470 MB.
  ![Assemblies et tas](./assemblies.svg)


| Assembly                                                  |   Debut (MB) | Fin (MB) | Variation (MB) |
| ----------------------------------------------------------- | -------------: | ---------: | ---------------: |
| OpenTelemetry.dll                                         |       17.467 |   17.465 |         -0.002 |
| System.Private.CoreLib.dll                                |       17.553 |   16.607 |         -0.946 |
| System.Collections.Concurrent.dll                         |        0.901 |    0.911 |          0.010 |
| System.Text.Json.dll                                      |        0.637 |    0.637 |          0.000 |
| Microsoft.Extensions.DependencyInjection.dll              |        0.199 |    0.199 |          0.000 |
| System.Linq.Expressions.dll                               |        0.139 |    0.143 |          0.004 |
| Microsoft.CSharp.dll                                      | indisponible |    0.137 |   indisponible |
| Microsoft.EntityFrameworkCore.dll                         |        0.131 |    0.131 |         -0.000 |
| System.Diagnostics.DiagnosticSource.dll                   |        0.121 |    0.111 |         -0.010 |
| Microsoft.Extensions.DependencyModel.dll                  |        0.092 |    0.092 |          0.000 |
| Microsoft.EntityFrameworkCore.Relational.dll              |        0.083 |    0.084 |          0.001 |
| Microsoft.Extensions.DependencyInjection.Abstractions.dll |        0.081 |    0.081 |          0.000 |
| System.Collections.dll                                    |        0.066 |    0.065 |         -0.000 |
| Serilog.dll                                               |        0.135 |    0.059 |         -0.076 |
| MassTransit.Abstractions.dll                              |        0.050 |    0.050 |          0.000 |
| MassTransit.dll                                           |        0.035 |    0.035 |          0.000 |
| Microsoft.EntityFrameworkCore.SqlServer.dll               |        0.029 |    0.029 |          0.000 |
| Microsoft.Data.SqlClient.dll                              |        0.030 |    0.024 |         -0.006 |
| MassTransit.RabbitMqTransport.dll                         |        0.012 |    0.012 |          0.000 |
| MassTransit.EntityFrameworkCoreIntegration.dll            |        0.001 |    0.001 |          0.000 |

**Attention :** le module declare le type, pas necessairement le composant qui retient l objet. Les tableaux et chaines de System.Private.CoreLib peuvent etre utilises par MassTransit ou EF. Ce tableau ne mesure pas la RSS de chaque DLL et n est pas une analyse des racines de retention.

- dotnet-gcdump avertit que .NET 10 ne garantit pas une capture sans perte sur les gros tas. Les totaux decrivent les graphes observes.

### DbContext observes dans les snapshots


| Type                                                         | Nombre debut | Nombre fin | Taille directe fin (MB) |
| -------------------------------------------------------------- | -------------: | -----------: | ------------------------: |
| `Egma.Template.Infrastructure.Database.AppDbContext`         |            1 |          1 |                0.000184 |
| `Egma.Template.Infrastructure.Database.MassTransitDbContext` |            2 |          2 |                0.000352 |

Les comptes portent sur les types concrets exacts, pas sur les services/options/delegues generiques qui referencent ces types. La taille directe ne comprend pas les graphes references. Zero objet dans le snapshot ne signifie pas zero allocation pendant la fenetre.

## 3. Allocations echantillonnees par piles d appels

- Attribution : trace complete sans evenement perdu.
- Evenements perdus : 0; echantillons sans pile : 0.
- Echantillons : 18444; volume estime : 1966.722 MB.
  ![Allocations par composant](./allocations.svg)


| Groupe de pile        | Allocations estimees (MB) | Echantillons | Part des echantillons ponderes |
| ----------------------- | --------------------------: | -------------: | -------------------------------: |
| SqlClient             |                   680.483 |         6376 |                         34.6 % |
| MassTransit           |                   483.609 |         4537 |                         24.6 % |
| Elastic               |                   298.668 |         2801 |                         15.2 % |
| Autres / non attribue |                   268.423 |         2519 |                         13.6 % |
| OpenTelemetry         |                   180.405 |         1694 |                          9.2 % |
| EF Core / DbContext   |                    55.134 |          517 |                          2.8 % |

- Les GCAllocationTick sont des echantillons de flux d allocations, pas un recensement objet par objet. AllocationAmount64 est une estimation du volume entre ticks.
- Attribution exclusive : une pile contenant MassTransit est classee MassTransit, meme si elle passe aussi par EF/SqlClient; sinon priorite EF/DbContext, SqlClient, Elastic, OpenTelemetry, puis non attribue.
- Les continuations async peuvent masquer l appelant : Autres/non attribue n est pas une preuve d absence de contribution de MassTransit.
- Les allocations et la memoire retenue sont deux mesures distinctes; le traceur ajoute lui-meme un cout memoire.

### Principales piles applicatives observees

**268.423 MB estimes, 2519 echantillons**

```text
Autres / non attribue
```

**261.129 MB estimes, 2449 echantillons**

```text
Elastic
Elastic.Channels!Elastic.Channels.Buffers.InboundBuffer`1+<WaitToReadAsync>d__31[System.__Canon].MoveNext()
Elastic.Channels!Elastic.Channels.BufferedChannelBase`3+<ConsumeInboundEventsAsync>d__65[System.__Canon,System.__Canon,System.__Canon].MoveNext()
System.Private.CoreLib!System.Runtime.CompilerServices.AsyncTaskMethodBuilder`1+AsyncStateMachineBox`1[System.Threading.Tasks.VoidTaskResult,Elastic.Channels.BufferedChannelBase`3+<ConsumeInboundEventsAsync>d__65[System.__Canon,System.__Canon,System.__Canon]].MoveNext()
Elastic.Channels!Elastic.Channels.Buffers.InboundBuffer`1+<WaitToReadAsync>d__31[System.__Canon].MoveNext()
System.Private.CoreLib!System.Runtime.CompilerServices.AsyncTaskMethodBuilder`1+AsyncStateMachineBox`1[Elastic.Channels.Buffers.WaitToReadResult,Elastic.Channels.Buffers.InboundBuffer`1+<WaitToReadAsync>d__31[System.__Canon]].MoveNext()
```

**112.154 MB estimes, 1052 echantillons**

```text
SqlClient
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlStatistics.GetDictionary()
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteReader(value class System.Data.CommandBehavior)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteDbDataReader(value class System.Data.CommandBehavior)
```

**102.665 MB estimes, 963 echantillons**

```text
SqlClient
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.ManagedSni.SniTcpHandle.Send(class Microsoft.Data.SqlClient.ManagedSni.SniPacket)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.TdsParserStateObject.SNIWritePacket(value class Microsoft.Data.SqlClient.PacketHandle,unsigned int32&,bool,bool,bool)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.TdsParserStateObject.ExecuteFlush()
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.TdsParser.TdsExecuteRPC(class Microsoft.Data.SqlClient.SqlCommand,class System.Collections.Generic.IList`1<class Microsoft.Data.SqlClient._SqlRPC>,int32,bool,class Microsoft.Data.Sql.SqlNotificationRequest,class Microsoft.Data.SqlClient.TdsParserStateObject,bool,bool,class System.Threading.Tasks.TaskCompletionSource`1<class System.Object>,int32,int32)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReaderTds(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,bool,int32,class System.Threading.Tasks.Task&,bool,bool,class Microsoft.Data.SqlClient.SqlDataReader,bool)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReader(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,class System.Threading.Tasks.TaskCompletionSource`1<class System.Object>,int32,class System.Threading.Tasks.Task&,bool&,bool,bool,class System.String)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteReader(value class System.Data.CommandBehavior)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteDbDataReader(value class System.Data.CommandBehavior)
```

**82.504 MB estimes, 774 echantillons**

```text
SqlClient
OpenTelemetry.Instrumentation.SqlClient!OpenTelemetry.Instrumentation.SqlClient.Implementation.SqlClientDiagnosticListener.OnEventWritten(class System.String,class System.Object)
OpenTelemetry.Instrumentation.SqlClient!OpenTelemetry.Instrumentation.DiagnosticSourceListener.OnNext(value class System.Collections.Generic.KeyValuePair`2<class System.String,class System.Object>)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.Diagnostics.SqlDiagnosticListener.WriteCommandBefore(class Microsoft.Data.SqlClient.SqlCommand,class Microsoft.Data.SqlClient.SqlTransaction,class System.String)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteReader(value class System.Data.CommandBehavior)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteDbDataReader(value class System.Data.CommandBehavior)
```

**79.974 MB estimes, 750 echantillons**

```text
SqlClient
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.TdsParser.TryProcessMetaData(int32,class Microsoft.Data.SqlClient.TdsParserStateObject,class Microsoft.Data.SqlClient._SqlMetaDataSet&,value class Microsoft.Data.SqlClient.SqlCommandColumnEncryptionSetting)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.TdsParser.TryRun(value class Microsoft.Data.SqlClient.RunBehavior,class Microsoft.Data.SqlClient.SqlCommand,class Microsoft.Data.SqlClient.SqlDataReader,class Microsoft.Data.SqlClient.BulkCopySimpleResultSet,class Microsoft.Data.SqlClient.TdsParserStateObject,bool&)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlDataReader.TryConsumeMetaData()
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlDataReader.get_MetaData()
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.FinishExecuteReader(class Microsoft.Data.SqlClient.SqlDataReader,value class Microsoft.Data.SqlClient.RunBehavior,class System.String,bool,bool,bool)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReaderTds(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,bool,int32,class System.Threading.Tasks.Task&,bool,bool,class Microsoft.Data.SqlClient.SqlDataReader,bool)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReader(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,class System.Threading.Tasks.TaskCompletionSource`1<class System.Object>,int32,class System.Threading.Tasks.Task&,bool&,bool,bool,class System.String)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteReader(value class System.Data.CommandBehavior)
```

**79.307 MB estimes, 744 echantillons**

```text
SqlClient
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReaderTds(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,bool,int32,class System.Threading.Tasks.Task&,bool,bool,class Microsoft.Data.SqlClient.SqlDataReader,bool)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.RunExecuteReader(value class System.Data.CommandBehavior,value class Microsoft.Data.SqlClient.RunBehavior,bool,class System.Threading.Tasks.TaskCompletionSource`1<class System.Object>,int32,class System.Threading.Tasks.Task&,bool&,bool,bool,class System.String)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteReader(value class System.Data.CommandBehavior)
Microsoft.Data.SqlClient!Microsoft.Data.SqlClient.SqlCommand.ExecuteDbDataReader(value class System.Data.CommandBehavior)
```

**56.813 MB estimes, 533 echantillons**

```text
MassTransit
Microsoft.EntityFrameworkCore.SqlServer!Microsoft.EntityFrameworkCore.SqlServer.Query.Internal.SqlServerDateDiffFunctionsTranslator..ctor(class Microsoft.EntityFrameworkCore.Query.ISqlExpressionFactory)
Microsoft.EntityFrameworkCore.SqlServer!Microsoft.EntityFrameworkCore.SqlServer.Query.Internal.SqlServerMethodCallTranslatorProvider..ctor(class Microsoft.EntityFrameworkCore.Query.RelationalMethodCallTranslatorProviderDependencies,class Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal.ISqlServerSingletonOptions)
Microsoft.EntityFrameworkCore!Microsoft.EntityFrameworkCore.DbContext.get_DbContextDependencies()
Microsoft.EntityFrameworkCore!Microsoft.EntityFrameworkCore.DbContext.get_ContextServices()
Microsoft.EntityFrameworkCore!Microsoft.EntityFrameworkCore.DbContext.get_DbContextDependencies()
Microsoft.EntityFrameworkCore!Microsoft.EntityFrameworkCore.DbContext.Set()
MassTransit.EntityFrameworkCoreIntegration!MassTransit.EntityFrameworkCoreIntegration.InboxCleanupService`1+<CleanUpInboxState>d__6[System.__Canon].MoveNext()
MassTransit.EntityFrameworkCoreIntegration!MassTransit.EntityFrameworkCoreIntegration.InboxCleanupService`1+<>c__DisplayClass5_0[System.__Canon].<ExecuteAsync>b__0()
```

## 4. Conclusion et prochaines etapes

- 5 heures ont ete observees sur le meme processus.
- Variation du tas observe apres GC : -1.248 MB.
- Pas de croissance du tas observe apres GC entre les captures. Cela ne met pas en evidence une fuite managee sur cette fenetre, sans exclure une fuite native ou sous une autre charge.
- Comparaison avec la fin du suivi precedent : 30.343 -> 38.717 (debut actuel) -> 37.470 MB (fin actuelle).
- Il existe un intervalle non surveille entre les deux suivis; la comparaison ne constitue pas une mesure continue.
- Si la RSS monte mais le tas apres GC reste stable, les allocations temporaires et les pages conservees/reutilisees par .NET sont des explications compatibles; cela ne prouve pas la cause native precise.
- Une hausse durable du tas apres GC a charge equivalente necessite une analyse des objets dominants et de leurs racines avant de conclure a une fuite.
- Le polling SQL peut expliquer des allocations repetitives. Ne pas confondre ce trafic avec une retention de DbContext : consulter les piles et la comparaison de snapshots.
- Les groupes SqlClient (34.6 %), MassTransit (24.6 %), Elastic (15.2 %), OpenTelemetry (9.2 %) et EF hors piles MassTransit (2.8 %) confirment plusieurs sources d'allocations. Les piles async et la priorite de classement empechent d'attribuer tout le cout SQL a un seul composant.
- Le compteur de memoire GC engagee baisse de 416.35 a 295.50 MB; cette baisse et celle de RSS sont compatibles avec une reutilisation/liberation de pages du runtime. La repartition native precise n'est pas mesuree.
- Le flag de GC apres consommation est reste inchange; aucun Gen2 n'a ete observe pendant la fenetre passive. Les GC complets des deux snapshots sont hors de cette fenetre.
- Aucun changement de code ou de configuration n'est justifie comme correction de fuite sur la seule base de ce suivi. Pour reduire le volume d'allocations, mesurer separement l'effet de la frequence de polling et de l'instrumentation/journalisation SQL, sans imposer de GC apres chaque polling.

## Sources locales

- [Compteurs CSV](./compteurs.csv)
- [Attribution des allocations JSON](./attribution.json)
- [Tas de debut JSON](./tas-debut.json)
- [Tas de fin JSON](./tas-fin.json)
- [Parametres et horaires](./run.json)

Les snapshots et traces restent locaux; ils peuvent contenir des informations sensibles et ne sont pas destines a une publication.
