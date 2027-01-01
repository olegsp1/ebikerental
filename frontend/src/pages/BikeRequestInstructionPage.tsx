import { Link } from 'react-router-dom'

export function BikeRequestInstructionPage() {
  return (
    <article className="legal-page instruction-page">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Заявка подана</p>
          <h1>Инструкция</h1>
        </div>
      </div>

      <section className="panel legal-page__section">
        <ol className="instruction-steps">
          <li>
            После подачи заявки дождитесь, пока администратор создаст сделку.
          </li>
          <li>
            Далее вам нужно перейти в СМС/MAX, перейти по ссылкам от Подпислон
            и подписать 2 документа — рамочный договор и акт приёма-передачи.
            <figure className="instruction-figure">
              <img
                src="/images/podpislon-sms.jpg"
                alt="Пример сообщений от Подпислон со ссылками и кодами подписания"
                loading="lazy"
              />
              <figcaption>
                Пример сообщений от Подпислон в СМС
              </figcaption>
            </figure>
          </li>
          <li>
            После подписания в личном кабинете{' '}
            <a
              href="https://ebike-rental-cheb.ru/account"
              target="_blank"
              rel="noreferrer"
            >
              https://ebike-rental-cheb.ru/account
            </a>{' '}
            появится QR-код и ссылка для оплаты.<p></p>
            Для перехода на nspk.ru нужны сертификаты минцифры{' '}
            <a
              href="https://www.gosuslugi.ru/landing/crt"
              target="_blank"
              rel="noreferrer"
            >
              https://www.gosuslugi.ru/landing/crt
            </a>
            .
          </li>
        </ol>
      </section>

      <p className="muted legal-page__links">
        <Link to="/account">Перейти в личный кабинет</Link>
        {' · '}
        <Link to="/#catalog">К списку велосипедов</Link>
      </p>
    </article>
  )
}
