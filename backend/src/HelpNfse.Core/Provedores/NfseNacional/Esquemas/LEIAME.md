# Esquemas XSD oficiais da NFS-e Nacional

Cópia sem alterações dos esquemas publicados pela SE/CGNFS-e em
https://www.gov.br/nfse/pt-br/biblioteca/documentacao-tecnica/producao-restrita
(pacote `esquemas-xsd-producao-restrita-20261208.zip`, leiaute DPS 1.02; o `xmldsig-core-schema.xsd` não mudou).

Usados para validar localmente o XML da DPS antes do envio. O `NFSe_v1.02.xsd` (documento da NFS-e
autorizada) só é usado nos testes, para validar as NFS-e fictícias de onde o DANFSe é gerado.

Ao atualizar o leiaute, substitua os arquivos pelo pacote oficial mais recente, ajuste `LeiauteDps.Versao` e
rode os testes de `NfseNacionalXmlTests` e `DanfseTests`.
A Sefin só aceita a versão do pacote vigente: uma DPS com versão antiga é rejeitada com **E1235**
(falha no esquema XML), mesmo passando na validação local.
