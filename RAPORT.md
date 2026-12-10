## 1\. Întrebarea
5: La ce volum devine gRPC mai rapid decât REST + JSON?

## 2\. Datele
Fișierul: "carti_10000.csv"

## 3\. Configurațiile
C1: REST + JSON 
C2: gRPC Client Streaming
C3: gRPC Client Streaming + compresie Gzip.

## 4\. Măsura 
Timpul de execuție (ms) și dimensiunea datelor transmise (octeți)

## 5\. Rezultatele
Cifrele afișate de program la rularea benchmark-ului pe volumele 10, 100, 1.000 și 10.000 de cărți:

* Pentru un volum de 10 cărți avem:
|Configurația|Rezultate|
|-|-|
|C1| 4,44 ms ; 2.326 octeți |
|C2| 6,03 ms ; 1.305 octeți |
|C3| 19,01 ms ; 1.305 octeți |

* Pentru un volum de 100 cărți avem:
|Configurația|Rezultate|
|-|-|
|C1| 3,13 ms ; 23.433 octeți |
|C2| 11,86 ms ; 13.237 octeți |
|C3| 27,38 ms ; 13.237 octeți |

* Pentru un volum de 1.000 cărți avem:
|Configurația|Rezultate|
|-|-|
|C1| 22,10 ms ; 235.119 octeți |
|C2| 79,19 ms ; 133.367 octeți |
|C3| 89,96 ms ; 133.367 octeți |

* Pentru un volum de 10.000 cărți avem:
|Configurația|Rezultate|
|-|-|
|C1| 186,83 ms ; 2.371.959 octeți |
|C2| 571,26 ms ; 1.351.418 octeți |
|C3| 682,29 ms ; 1.351.418 octeți |

## 6\. Concluzia 
Pentru a răspunde la întrebarea proiectului, trebuie să ne uităm la 2 aspecte: dimensiunea datelor și timpul de execuție.
În ceea ce privește dimensiunea datelor, observăm că gRPC este mai eficient încă de la 10 cărți, ocupând cu ~43% mai puțin 
spațiu decât REST + JSON la toate volumele (de exemplu, 1,35 MB față de 2,37 MB la 10.000 de cărți). Însă, din punct de vedere al
timpului de execuție, observăm că gRPC nu ajunge să fie mai rapid decât REST + JSON nici la 10.000 de cărți (571,26 ms față de 186,83 
ms), deoarece trimiterea tuturor cărților într-un singur pachet JSON durează mai puțin decât trimiterea lor una câte una pe stream.

Configurația aleasă: C2 - Client Streaming
Dintre cele 3 configurații, sunt de părere că configurația C2 este mai potrivită în multe situații, deoarece economisește aproape
jumătate din traficul de rețea, ceea ce contează mult pe o rețea reală, cu internet mai lent și evită timpul suplimentar pierdut 
cu arhivarea Gzip din C3 (682,29 ms).

## 7\. Implementarea
Implementarea o regăsim în fișierele ce urmează:
* Biblioteca/Protos/recommender.proto
* Biblioteca/Services/RecommenderGrpcService.cs
* Biblioteca/Api/LibraryApi.cs
* Biblioteca.Client/Protos/recommender.proto
* Biblioteca.Client/Program.cs

## 8\. Folosirea AI
* Instrumente folosite: Gemini
* La ce pași: Documentare suplimentară despre funcționarea gRPC Client Streaming și compresia Gzip
			  Depanarea erorilor întâmpinate pe parcurs
			  Îndrumarea spre practici mai bune în vederea obținerii unor măsurători corecte (apelul de warm-up din program.cs)



